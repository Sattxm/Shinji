namespace Shinji.Settings;

/// <summary>
/// The few colours a theme is made of (RGB). <see cref="ThemePalette.From"/> derives every Theme.xaml key from them;
/// <see cref="Overrides"/> (ARGB) pins a key to an exact value instead.
/// </summary>
public sealed record ThemeSeed(string Id, uint Base, uint Surface, uint SurfaceHover, uint Stroke, uint Text, uint Subtext,
    uint Accent, uint Success, uint Warning, uint Danger)
{
    /// <summary>Missing means 8% of the way from Base to black.</summary>
    public uint? Mantle { get; init; }
    /// <summary>Missing means 16% of the way from Base to black.</summary>
    public uint? Crust { get; init; }
    public uint? BgEnd { get; init; }
    public IReadOnlyDictionary<string, uint> Overrides { get; init; } = new Dictionary<string, uint>();
}

/// <summary>Every colour key of Theme.xaml (ARGB) for one theme.</summary>
public sealed partial class ThemePalette
{
    readonly Dictionary<string, uint> _colours;

    ThemePalette(string id, Dictionary<string, uint> colours, uint? bgEnd)
    {
        Id = id;
        _colours = colours;
        BgEnd = bgEnd;
    }

    public string Id { get; }
    public uint? BgEnd { get; }
    /// <summary>A light Discord palette (dark text on veils of white).</summary>
    public bool IsLight { get; private set; }
    /// <summary>How far down the window the first colour holds before the gradient starts (0 to 1).</summary>
    public double BgHold { get; private set; }
    public IReadOnlyCollection<string> Keys => _colours.Keys;
    public uint this[string key] => _colours[key];

    public static ThemePalette From(ThemeSeed s)
    {
        static uint Mix(uint a, uint b, double amount) => ThemeColors.Mix(a, b, amount);
        uint mantle = s.Mantle ?? Mix(s.Base, 0, 0.08), crust = s.Crust ?? Mix(s.Base, 0, 0.16);
        uint fieldFill = Mix(s.Base, crust, 0.5);
        uint controlStroke = Mix(s.Stroke, s.Text, 0.35), strokeStrong = Mix(s.Stroke, s.Text, 0.12);
        uint onAccent = ThemeColors.Contrast(s.Accent, crust) >= ThemeColors.Contrast(s.Accent, s.Text) ? crust : s.Text;
        uint pointerOver = Mix(fieldFill, s.Surface, 0.5);
        uint Soft(uint x) => Mix(s.Base, x, 0.15);

        var c = new Dictionary<string, uint>
        {
            ["Bg"] = s.Base, ["NavBg"] = mantle, ["Surface"] = s.Surface, ["CardHover"] = s.SurfaceHover, ["FlyoutRaised"] = s.SurfaceHover,
            ["Stroke"] = s.Stroke, ["StrokeStrong"] = strokeStrong, ["ControlStroke"] = controlStroke,
            ["TextPrimary"] = s.Text, ["TextSecondary"] = s.Subtext, ["Idle"] = Mix(s.Subtext, s.Base, 0.15),
            // The video area never follows the theme: a clip's colours are judged on Shinji's near black.
            ["FieldFill"] = fieldFill, ["Hero"] = crust, ["Player"] = 0x171211,
            ["FloatingBar"] = crust | 0xE8000000u,
            ["Accent"] = s.Accent, ["AccentHover"] = Mix(s.Accent, 0xFFFFFF, 0.15), ["AccentSoft"] = Mix(s.Base, s.Accent, 0.13),
            ["AccentPressed"] = Mix(s.Accent, s.Base, 0.12), ["AccentChosen"] = Mix(s.Surface, s.Accent, 0.18),
            ["OnAccent"] = onAccent,
            ["Success"] = s.Success, ["SuccessSoft"] = Soft(s.Success),
            ["Warning"] = s.Warning, ["WarningSoft"] = Soft(s.Warning),
            ["Danger"] = s.Danger, ["DangerSoft"] = Soft(s.Danger),
            ["HoverFill"] = 0x14FFFFFF, ["PressFill"] = 0x0FFFFFFF,
            // White tints a dark page needs (a choice card at rest and held, a ghost button and an icon button hovered), the
            // keyboard focus ring, and the icon on a StrokeStrong disc: a light theme turns them to black.
            ["ChoiceFill"] = 0x0DFFFFFF, ["ChoicePress"] = 0x0AFFFFFF, ["GhostHover"] = 0x26FFFFFF, ["IconHover"] = 0x1FFFFFFF,
            ["FocusRing"] = 0xFFFFFFFF, ["OnStrokeStrong"] = 0xFFFFFFFF, ["NumberFill"] = crust,
            ["AccentText"] = s.Accent, ["OnVideoText"] = 0xF5ECEA, ["OnVideoAccent"] = s.Accent, ["EditorFrame"] = s.Base,
            ["Panel"] = crust, ["PanelSolid"] = crust, ["TimelineCard"] = s.Base, ["BoxFill"] = s.Base,
            // Fluent's own keys, by role.
            ["ComboBoxBorderBrushPointerOver"] = controlStroke, ["TextControlBorderBrushPointerOver"] = controlStroke,
            ["ComboBoxBackgroundPointerOver"] = pointerOver, ["TextControlBackgroundPointerOver"] = pointerOver,
            ["ComboBoxBackgroundFocused"] = fieldFill, ["TextControlBackgroundFocused"] = fieldFill,
            ["ComboBoxBorderBrushFocused"] = strokeStrong,
            ["ComboBoxBackgroundDisabled"] = fieldFill, ["TextControlBackgroundDisabled"] = fieldFill,
            ["ComboBoxBorderBrushDisabled"] = s.Stroke, ["TextControlBorderBrushDisabled"] = s.Stroke,
            ["ComboBoxDropDownBackground"] = s.Surface, ["ContextMenuBackground"] = s.Surface,
            ["FlyoutBackground"] = s.Surface, ["ToolTipBackground"] = s.Surface,
            ["ComboBoxDropDownBorderBrush"] = s.Stroke, ["ContextMenuBorderBrush"] = s.Stroke,
            ["FlyoutBorderBrush"] = s.Stroke, ["ToolTipBorderBrush"] = s.Stroke,
            ["ComboBoxItemBackgroundSelected"] = s.SurfaceHover,
        };
        foreach (var key in c.Keys.ToList())
            if ((c[key] >> 24) == 0) c[key] |= 0xFF000000u;
        // Veils and fades keep their own alpha (HeroClear is see-through), so they are added after the opaque fix.
        foreach (var (key, alpha, rgb) in new (string, uint, uint)[]
        {
            ("Scrim", 0xB0, crust), ("ScrimSaving", 0xC0, crust), ("ScrimShare", 0xC8, crust), ("ScrimDeep", 0xD8, crust),
            ("HeroFade", 0x99, crust), ("HeroClear", 0x00, crust),
            ("Strip", 0xFF, crust), ("StripShade", 0xC0, crust), ("TileFill", 0xFF, crust), ("RingDisc", 0xEE, crust), ("SeekTip", 0xD0, crust),
        })
            c[key] = alpha << 24 | (rgb & 0xFFFFFF);
        c["TimelineChosen"] = 0xFF000000u | Mix(s.Stroke, s.Subtext, 0.1);
        foreach (var (key, argb) in s.Overrides) c[key] = argb;
        return new ThemePalette(s.Id, c, s.BgEnd);
    }

    /// <summary>
    /// Captain Purple, Shinji's default look (DESIGN_SYSTEM.md): charcoal pages over obsidian, royal purple for active
    /// controls, soft violet where the accent is read as text (royal purple measures about 2.9:1 on charcoal; soft violet
    /// about 6.6:1), captain gold kept for the brand. The video area stays neutral near-black in every theme.
    /// </summary>
    public static readonly ThemeSeed ShinjiSeed = new("shinji",
        Base: 0x16141C, Surface: 0x1C1924, SurfaceHover: 0x251B35, Stroke: 0x2B2734, Text: 0xF2EFF7, Subtext: 0xA8A4B2,
        Accent: 0x7952B3, Success: 0x4ADE80, Warning: 0xF59E0B, Danger: 0xEF4444)
    {
        Mantle = 0x110F15,
        Crust = 0x0D0C10,
        Overrides = new Dictionary<string, uint>
        {
            ["OnAccent"] = 0xFFF2EFF7,
            ["AccentText"] = 0xFFA78BFA,
            ["OnVideoAccent"] = 0xFFA78BFA,
            ["OnVideoText"] = 0xFFF2EFF7,
            ["Idle"] = 0xFF777381,
            ["Player"] = 0xFF0B0A0D,
            ["FocusRing"] = 0xFFA78BFA,
            ["TimelineChosen"] = 0xFF3B2F52,
        },
    };

    /// <summary>Captain Gold: the same charcoal and obsidian with muted gold as the accent (dark text on gold buttons).</summary>
    public static readonly ThemeSeed CaptainGoldSeed = new("captain-gold",
        Base: 0x16141C, Surface: 0x1C1924, SurfaceHover: 0x24202C, Stroke: 0x2B2734, Text: 0xF2EFF7, Subtext: 0xA8A4B2,
        Accent: 0xD4B477, Success: 0x4ADE80, Warning: 0xF59E0B, Danger: 0xEF4444)
    {
        Mantle = 0x110F15,
        Crust = 0x0D0C10,
        Overrides = new Dictionary<string, uint>
        {
            ["OnAccent"] = 0xFF0D0C10,
            ["AccentText"] = 0xFFD4B477,
            ["OnVideoAccent"] = 0xFFD4B477,
            ["OnVideoText"] = 0xFFF2EFF7,
            ["Idle"] = 0xFF777381,
            ["Player"] = 0xFF0B0A0D,
            ["FocusRing"] = 0xFFD4B477,
        },
    };

    /// <summary>Obsidian: the darkest look, pages on obsidian itself, soft violet accent, minimal colour.</summary>
    public static readonly ThemeSeed ObsidianSeed = new("obsidian",
        Base: 0x0D0C10, Surface: 0x16141C, SurfaceHover: 0x1C1924, Stroke: 0x24212C, Text: 0xF2EFF7, Subtext: 0xA8A4B2,
        Accent: 0xA78BFA, Success: 0x4ADE80, Warning: 0xF59E0B, Danger: 0xEF4444)
    {
        Mantle = 0x09080B,
        Crust = 0x060508,
        Overrides = new Dictionary<string, uint>
        {
            ["OnAccent"] = 0xFF0D0C10,
            ["AccentText"] = 0xFFA78BFA,
            ["Idle"] = 0xFF777381,
            ["Player"] = 0xFF060508,
            ["FocusRing"] = 0xFFA78BFA,
        },
    };

    /// <summary>The built-in looks by id, in the order the Appearance card offers them.</summary>
    public static readonly IReadOnlyList<ThemeSeed> BuiltIn = [ShinjiSeed, CaptainGoldSeed, ObsidianSeed];
}
