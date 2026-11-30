using System.Globalization;

namespace Shinji.Settings;

/// <summary>Turns the saved appearance into the palette the app wears. Never throws: anything unreadable means its default.</summary>
public static class ThemeChoice
{
    /// <summary>Only "custom" with a readable first colour wears Discord's rules; any other id (a beta 76 ready theme, "windows") is Shinji.</summary>
    public static bool IsCustom(AppearanceSettings a) => a.Theme == "custom" && TryHex(a.First, out _);

    public static ThemePalette Resolve(AppearanceSettings a) =>
        IsCustom(a) && TryHex(a.First, out var first)
            ? ThemePalette.Discord(first, TryHex(a.Second, out var second) ? second : null)
            : ThemePalette.From(ThemePalette.ShinjiSeed);

    /// <summary>"#RRGGBB" or "RRGGBB".</summary>
    public static bool TryHex(string? s, out uint rgb)
    {
        rgb = 0;
        s = s?.TrimStart('#');
        return s is { Length: 6 } && uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
    }
}
