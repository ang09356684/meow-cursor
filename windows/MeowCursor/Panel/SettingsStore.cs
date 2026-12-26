using System.Windows.Threading;
using MeowCursor.Core;
using MeowCursor.Core.Settings;
using MeowCursor.Guard;

namespace MeowCursor.Panel;

/// <summary>The settings of this moment and their file. A slider changes them many times a second, so saving waits a little.</summary>
internal sealed class SettingsStore
{
    private const int ReadTries = 10, ReadPauseMs = 100;

    private readonly string path;
    private readonly bool canSave = true;
    private readonly DispatcherTimer saving = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public SettingsStore(string path)
    {
        this.path = path;
        Current = Load(path, out canSave);
        saving.Tick += (_, _) => Flush();
    }

    public event Action? Changed;

    public UserSettings Current { get; private set; }

    public void Update(Func<UserSettings, UserSettings> change)
    {
        var next = change(Current);
        if (ReferenceEquals(next, Current)) return;
        Current = next;
        saving.Stop();
        saving.Start();
        Changed?.Invoke();
    }

    /// <summary>Writes what has not been written yet.</summary>
    public void Flush()
    {
        if (!saving.IsEnabled) return;
        saving.Stop();
        if (!canSave) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SafeFile.Write(path, SettingsFile.ToJson(Current));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Everything still works until the program ends. The timer goes on, so it is tried again.
            Log.Write("could not save the settings", e);
            saving.Start();
        }
    }

    /// <summary>What the user made is worth more than a clean start: a file that cannot be used is never simply replaced.</summary>
    private static UserSettings Load(string path, out bool canSave)
    {
        canSave = true;
        for (var tries = 1; ; tries++)
        {
            try
            {
                if (!File.Exists(path)) return new UserSettings();
                if (SettingsFile.TryFromJson(File.ReadAllBytes(path)) is { } settings) return settings;
                Log.Write("the settings are damaged, a copy is kept");
                File.Move(path, path + ".damaged", overwrite: true);
                return new UserSettings();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A virus scanner or a backup may hold it for a moment.
                if (tries < ReadTries)
                {
                    Thread.Sleep(ReadPauseMs);
                    continue;
                }
                Log.Write("could not read the settings, so nothing is saved this time", e);
                canSave = false;
                return new UserSettings();
            }
        }
    }
}
