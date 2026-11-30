// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using Shinji.Quality.Probe;

namespace Shinji.Quality.Planning;

/// <summary>How the source fills the output frame.</summary>
public enum FitMode
{
    /// <summary>Scale to cover the frame and crop the rest (no bars). The default for vertical gameplay.</summary>
    Fill,
    /// <summary>Scale to fit inside the frame with bars of <see cref="Composition.PadColor"/> (only when chosen).</summary>
    Fit,
    /// <summary>Fit inside the frame over a blurred, darkened copy of itself.</summary>
    BlurredBackground,
    /// <summary>Crop the given source rectangle, then fill the frame with it.</summary>
    Manual,
}

/// <summary>A rectangle in source pixels (as displayed, after rotation).</summary>
public sealed record CropRect(int X, int Y, int Width, int Height);

/// <summary>The output frame and how the source is placed in it (spec §45).</summary>
/// <param name="FocusX">Fill: which part stays when cropping sideways (0 left, 0.5 centre, 1 right).</param>
/// <param name="FocusY">Fill: which part stays when cropping vertically.</param>
public sealed record Composition(int Width, int Height, FitMode Mode = FitMode.Fill, double FocusX = 0.5, double FocusY = 0.5,
    CropRect? Crop = null, string PadColor = "black")
{
    public static Composition Vertical1080(FitMode mode = FitMode.Fill) => new(1080, 1920, mode);
    public static Composition Vertical1440(FitMode mode = FitMode.Fill) => new(1440, 2560, mode);
    public static Composition Vertical2160(FitMode mode = FitMode.Fill) => new(2160, 3840, mode);

    public void Validate()
    {
        if (Width < 16 || Height < 16 || Width > 8192 || Height > 8192 || Width % 2 != 0 || Height % 2 != 0)
            throw new SqeException(SqeError.InvalidRequest, $"The output size {Width}×{Height} must be even and between 16 and 8192 pixels.");
        if (Mode == FitMode.Manual && Crop is null)
            throw new SqeException(SqeError.InvalidRequest, "A manual composition needs a crop rectangle.");
        if (FocusX is < 0 or > 1 || FocusY is < 0 or > 1)
            throw new SqeException(SqeError.InvalidRequest, "The focus point must be between 0 and 1.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(PadColor, "^(#[0-9A-Fa-f]{6}|[a-z]{3,20})$"))
            throw new SqeException(SqeError.InvalidRequest, "The background colour must be #RRGGBB or a colour name.");
    }
}

/// <summary>Ordinary colour adjustments applied at export (the editor previews the same values live).</summary>
public sealed record ColorGrade
{
    /// <summary>-1..1 (0 = unchanged).</summary>
    public double Brightness { get; init; }
    /// <summary>0..2 (1 = unchanged).</summary>
    public double Contrast { get; init; } = 1;
    /// <summary>0..3 (1 = unchanged).</summary>
    public double Saturation { get; init; } = 1;
    /// <summary>0.1..10 (1 = unchanged).</summary>
    public double Gamma { get; init; } = 1;
    /// <summary>A .cube LUT applied after the adjustments.</summary>
    public string? LutPath { get; init; }
    /// <summary>0..1: how much of the LUT's result is mixed in.</summary>
    public double LutIntensity { get; init; } = 1;
    /// <summary>-1..1: lifts muted colours more than saturated ones (0 = unchanged); avoids neon on already-vivid scenes.</summary>
    public double Vibrance { get; init; }
    /// <summary>White balance in kelvin, 2000..12000 (6500 = unchanged); lower is warmer, higher cooler.</summary>
    public double TemperatureK { get; init; } = 6500;
    /// <summary>0..0.25: raises the darkest values (shadow detail in dark games) without flattening mid-tones.</summary>
    public double ShadowLift { get; init; }
    /// <summary>0..0.25: rolls the brightest values off (keeps highlights from clipping).</summary>
    public double HighlightRoll { get; init; }
    /// <summary>Split toning, -0.3..0.3 per channel: tint added to shadows and to highlights (colorbalance).</summary>
    public double ShadowR { get; init; }
    public double ShadowG { get; init; }
    public double ShadowB { get; init; }
    public double HighlightR { get; init; }
    public double HighlightG { get; init; }
    public double HighlightB { get; init; }
    /// <summary>0..1: darkened corners (0 = none).</summary>
    public double Vignette { get; init; }
    /// <summary>0..1: how much of the whole look is mixed with the original picture (1 = all of it).</summary>
    public double Intensity { get; init; } = 1;

    public bool IsIdentity => Intensity <= 0 || Brightness == 0 && Contrast == 1 && Saturation == 1 && Gamma == 1 && LutPath == null
        && Vibrance == 0 && TemperatureK == 6500 && ShadowLift == 0 && HighlightRoll == 0 && Vignette == 0
        && ShadowR == 0 && ShadowG == 0 && ShadowB == 0 && HighlightR == 0 && HighlightG == 0 && HighlightB == 0;

    public void Validate()
    {
        if (Brightness is < -1 or > 1 || Contrast is < 0 or > 2 || Saturation is < 0 or > 3 || Gamma is < 0.1 or > 10 || LutIntensity is < 0 or > 1
            || Vibrance is < -1 or > 1 || TemperatureK is < 2000 or > 12000 || ShadowLift is < 0 or > 0.25 || HighlightRoll is < 0 or > 0.25
            || Vignette is < 0 or > 1 || Intensity is < 0 or > 1
            || new[] { ShadowR, ShadowG, ShadowB, HighlightR, HighlightG, HighlightB }.Any(t => t is < -0.3 or > 0.3))
            throw new SqeException(SqeError.InvalidRequest, "A colour adjustment is outside its range.");
        if (LutPath != null && (!File.Exists(LutPath) || !LutPath.EndsWith(".cube", StringComparison.OrdinalIgnoreCase)))
            throw new SqeException(SqeError.InvalidRequest, "The LUT must be an existing .cube file.");
    }
}

/// <summary>What to do with frames above the output frame rate (a 120/144/240 fps recording going to 60).</summary>
public enum HighFpsHandling
{
    /// <summary>Keep every n-th frame: crisp frames, motion as recorded.</summary>
    Drop,
    /// <summary>Blend the frames that fall in each output frame: real temporal motion blur from real frames.</summary>
    Blend,
}

/// <summary>A part of the source, in seconds.</summary>
public sealed record TrimRange(double StartSeconds, double? EndSeconds)
{
    public void Validate(double sourceDuration)
    {
        if (StartSeconds < 0 || EndSeconds is { } e && (e <= StartSeconds || sourceDuration > 0 && StartSeconds >= sourceDuration))
            throw new SqeException(SqeError.InvalidRequest, "The trim range is empty or outside the clip.");
    }
}

/// <summary>Everything the user chose for one export. Frozen into a job when rendering starts (spec §31).</summary>
public sealed record ExportRequest
{
    public required string SourcePath { get; init; }
    /// <summary>The TikTok delivery file (.mp4).</summary>
    public required string OutputPath { get; init; }
    /// <summary>Maximum Quality's archive master (.mp4); defaults beside the output with " (master)".</summary>
    public string? MasterOutputPath { get; init; }
    public string MethodId { get; init; } = "auto";
    public TrimRange? Trim { get; init; }
    /// <summary>Null keeps the source framing (no crop or bars), only resized to fit the method's frame when larger.</summary>
    public Composition? Composition { get; init; }
    public ColorGrade? Grade { get; init; }
    public HighFpsHandling HighFps { get; init; } = HighFpsHandling.Drop;
    /// <summary>Overrides the method's frame rate (never above the method's cap). Null: the source rate, capped.</summary>
    public Rational? TargetFps { get; init; }
    /// <summary>Contrast-adaptive sharpening after the final scale (0 off .. 1 strong). Off unless chosen.</summary>
    public double Sharpen { get; init; }
    /// <summary>Mild temporal/spatial denoise before scaling. Off unless chosen.</summary>
    public bool Denoise { get; init; }
    /// <summary>Which audio track (0 = the first, the full mix in Shinji/OBS recordings).</summary>
    public int AudioTrack { get; init; }
    /// <summary>Remove tags (editor names, locations, dates) from the output; nothing false is written in their place.</summary>
    public bool StripMetadata { get; init; } = true;
    public string? PreferredEncoder { get; init; }
    public bool PreferHardware { get; init; } = true;
    public string? MethodsOverridePath { get; init; }
    /// <summary>Temporal motion blur (Fast mode: real frames blended, never across cuts). Null: off.</summary>
    public Blur.MotionBlurOptions? MotionBlur { get; init; }
    /// <summary>
    /// AI frame interpolation (RIFE) to this rate before the export. Null: off. Refused when the source already has this
    /// rate or more (genuine motion is never re-invented), and when no RIFE runtime is installed.
    /// </summary>
    public Rational? InterpolateTo { get; init; }
    /// <summary>AI upscaling/restoration (Real-ESRGAN) before everything else. Null: off. Never switched on by a method.</summary>
    public Ai.UpscaleOptions? Upscale { get; init; }

    /// <summary>Whether the picture itself changes (then the video must be re-encoded; Turbo cannot be used).</summary>
    public bool ChangesPixels(MediaInfo media) =>
        Composition is { } c && !(media.Video is { } v && c.Width == v.DisplayWidth && c.Height == v.DisplayHeight && c.Mode is FitMode.Fill or FitMode.Fit)
        || Grade is { IsIdentity: false } || Sharpen > 0 || Denoise || MotionBlur != null || InterpolateTo != null || Upscale != null;
}
