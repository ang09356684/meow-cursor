using System.Security;
using MeowCursor.Guard;
using Microsoft.Win32;

namespace MeowCursor;

/// <summary>Light or dark, as chosen in the settings of Windows.</summary>
internal static class SystemTheme
{
    private const string Key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", LightApps = "AppsUseLightTheme";

    public static bool IsDark()
    {
        try
        {
            return Registry.GetValue(Key, LightApps, 1) is 0;
        }
        catch (Exception e) when (e is SecurityException or IOException)
        {
            Log.Write("could not read the theme of Windows", e);
            return false;
        }
    }
}
