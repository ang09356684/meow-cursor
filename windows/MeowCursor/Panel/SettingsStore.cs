using System.Windows.Threading;
using MeowCursor.Core;
using MeowCursor.Core.Settings;
using MeowCursor.Guard;

namespace MeowCursor.Panel;

/// <summary>The settings of this moment and their file. A slider changes them many times a second, so saving waits a little.</summary>
internal sealed class SettingsStore
{
    private readonly string path;
    private readonly DispatcherTimer saving = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public SettingsStore(string path)
    {
        this.path = path;
        Current = Load(path);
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
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SafeFile.Write(path, SettingsFile.ToJson(Current));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Everything still works until the program ends; the next change tries again.
            Log.Write("could not save the settings", e);
        }
    }

    private static UserSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? SettingsFile.FromJson(File.ReadAllBytes(path)) : new UserSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("could not read the settings", e);
            return new UserSettings();
        }
    }
}
