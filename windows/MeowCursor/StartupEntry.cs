using System.Security;
using MeowCursor.Guard;
using Microsoft.Win32;

namespace MeowCursor;

/// <summary>Whether Windows opens the cat when the user signs in.</summary>
internal interface IStartupEntry
{
    /// <summary>What will really happen at the next sign-in.</summary>
    bool IsOn { get; }

    /// <summary>Called once at every start: makes the list of Windows agree with the setting, without overruling the user.</summary>
    void Agree(bool wanted);

    /// <summary>The user used the switch. False when Windows refused.</summary>
    bool TrySet(bool on);
}

/// <summary>
/// The list "Run" of this user. No administrator is needed, and the entry can also be switched off in the task manager and
/// in the settings of Windows. Those two write down their "off" in a second list.
/// </summary>
/// <param name="program">The program to start.</param>
/// <param name="root">Where the lists are; tests use another place.</param>
/// <param name="isInstalled">False for a copy a developer just built: it never puts itself into the list.</param>
internal sealed class StartupEntry(string program, RegistryKey root, bool isInstalled) : IStartupEntry
{
    /// <summary>Tells the program that nobody opened it by hand, so no window should appear.</summary>
    public const string Flag = "--at-sign-in";

    public const string RunList = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ApprovedList = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string Name = "Meow Cursor";

    private string Command => $"\"{program}\" {Flag}";

    public bool IsOn
    {
        get
        {
            try
            {
                return Read() is not null && !IsSwitchedOffInWindows();
            }
            catch (Exception e) when (IsRefusal(e))
            {
                return false;
            }
        }
    }

    public void Agree(bool wanted)
    {
        try
        {
            if (!wanted) Remove();
            // The folder may have been moved since the last time. An "off" in the task manager stays as it is.
            else if (Read() is { } known ? known != Command : isInstalled) Write();
        }
        catch (Exception e) when (IsRefusal(e))
        {
            Log.Write("could not check the start with Windows", e);
        }
    }

    public bool TrySet(bool on)
    {
        try
        {
            if (on) Write();
            else Remove();
            // An old "off" from the task manager would win over the switch the user just used.
            using var approved = root.OpenSubKey(ApprovedList, writable: true);
            approved?.DeleteValue(Name, throwOnMissingValue: false);
            return true;
        }
        catch (Exception e) when (IsRefusal(e))
        {
            Log.Write("could not change the start with Windows", e);
            return false;
        }
    }

    private string? Read()
    {
        using var list = root.OpenSubKey(RunList);
        return list?.GetValue(Name) as string;
    }

    private void Write()
    {
        using var list = root.CreateSubKey(RunList);
        list.SetValue(Name, Command);
    }

    private void Remove()
    {
        using var list = root.OpenSubKey(RunList, writable: true);
        list?.DeleteValue(Name, throwOnMissingValue: false);
    }

    /// <summary>The first byte is odd when the entry is off.</summary>
    private bool IsSwitchedOffInWindows()
    {
        using var approved = root.OpenSubKey(ApprovedList);
        return approved?.GetValue(Name) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
    }

    private static bool IsRefusal(Exception e) => e is UnauthorizedAccessException or SecurityException or IOException;
}

/// <summary>For tests: remembers the switch and leaves Windows alone.</summary>
internal sealed class PretendStartupEntry : IStartupEntry
{
    public bool IsOn { get; private set; }

    public void Agree(bool wanted) => IsOn = wanted;

    public bool TrySet(bool on)
    {
        IsOn = on;
        return true;
    }
}
