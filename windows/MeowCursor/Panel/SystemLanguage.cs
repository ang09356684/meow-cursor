using System.Globalization;
using MeowCursor.Core.Text;

namespace MeowCursor.Panel;

/// <summary>The language of Windows, for people who did not pick one.</summary>
internal static class SystemLanguage
{
    public static Language Current { get; } = Languages.Match([CultureInfo.CurrentUICulture.Name, CultureInfo.InstalledUICulture.Name]);

    public static Language Resolve(Language? choice) => choice ?? Current;
}
