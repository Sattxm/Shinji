// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using Shinji.Quality.Blur;
using Shinji.Quality.Probe;

namespace Shinji.Quality.Planning;

/// <summary>
/// Builds the video filter graph in the order of spec §65: de-interlace, colour normalisation, constant timing, frame-rate
/// reduction (drop or blend), denoise, composition, grading, final sharpening, pixel format. A stage is only added when
/// it changes something. Labels: input [0:v:N], output [vout] (and [vmaster] for Maximum Quality).
/// </summary>
public static class FilterGraph
{
    static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>
    /// BT.709 limited-range tags on the frames themselves. Newer FFmpeg (the bundled 9.1) takes the encoder's colour tags
    /// from the frames, so the -color_* output options alone left primaries and transfer unset and validation refused the
    /// file; the output options stay for older FFmpeg.
    /// </summary>
    public const string Bt709Frames = "setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709:range=tv";

    /// <summary>Filters that turn the source's colours into SDR BT.709 limited range (empty when already so).</summary>
    public static List<string> ColorToBt709(VideoStreamInfo v, out string? note)
    {
        note = null;
        var c = v.Color;
        if (c.IsHdr)
        {
            // Linearise, tone map to SDR in BT.709 primaries, back to BT.709 gamma, limited range (zimg; Hable keeps highlights).
            string tin = c.IsHlg ? "arib-std-b67" : "smpte2084";
            string pin = c.Primaries ?? "bt2020";
            string min = c.Matrix is "bt2020nc" or "bt2020c" ? c.Matrix : "bt2020nc";
            note = $"HDR ({(c.IsHlg ? "HLG" : "PQ")}) is tone mapped to SDR BT.709 (Hable curve).";
            return
            [
                $"zscale=tin={tin}:pin={pin}:min={min}:rin={(c.IsFullRange ? "full" : "limited")}:t=linear:npl=100",
                "format=gbrpf32le",
                "zscale=p=bt709",
                "tonemap=tonemap=hable:desat=0",
                "zscale=t=bt709:m=bt709:r=limited",
                // Hand the rest of the graph a known 8-bit 4:2:0 picture. Without this, filters after zscale receive its
                // float-derived format; FFmpeg 6.1's boxblur then aborts with heap corruption (found by HDR + blurred
                // background: exit 134 "corrupted size vs. prev_size"; KNOWN_LIMITATIONS.md).
                "format=yuv420p",
            ];
        }
        // SDR: swscale converts matrix and range exactly; untagged HD is BT.709, untagged SD BT.601 (the usual convention).
        string inMatrix = c.IsBt601 ? "bt601" : c.Matrix == "bt709" ? "bt709" : c.Matrix == null ? (Math.Min(v.DisplayWidth, v.DisplayHeight) >= 720 ? "bt709" : "bt601") : "bt709";
        bool fullIn = c.IsFullRange || v.PixelFormat == "yuvj420p";
        if (inMatrix == "bt709" && !fullIn)
        {
            if (c.Matrix == null)
                note = "the source is untagged, so it is treated as BT.709 (HD convention);";
            return [];
        }
        note = (inMatrix == "bt601" ? "BT.601 colours are converted to BT.709" : "Colours stay BT.709") + (fullIn ? "; full range is converted to limited range." : ".");
        return [$"scale=in_color_matrix={inMatrix}:out_color_matrix=bt709:in_range={(fullIn ? "pc" : "tv")}:out_range=tv"];
    }

    /// <summary>The filters placing the picture in the output frame (or fitting it in the method's box when no composition).</summary>
    public static string Compose(Composition? comp, VideoStreamInfo v, int boxW, int boxH, out int outW, out int outH)
    {
        if (comp == null)
        {
            // Keep the framing: orient the method's box like the source and only ever shrink to fit it.
            bool portrait = v.DisplayHeight >= v.DisplayWidth;
            int bw = portrait ? Math.Min(boxW, boxH) : Math.Max(boxW, boxH), bh = portrait ? Math.Max(boxW, boxH) : Math.Min(boxW, boxH);
            double scale = Math.Min(1.0, Math.Min((double)bw / v.DisplayWidth, (double)bh / v.DisplayHeight));
            outW = Even(v.DisplayWidth * scale);
            outH = Even(v.DisplayHeight * scale);
            return $"scale={outW}:{outH}:flags=lanczos";
        }
        int w = comp.Width, h = comp.Height;
        outW = w;
        outH = h;
        switch (comp.Mode)
        {
            case FitMode.Fill:
                return $"scale={w}:{h}:force_original_aspect_ratio=increase:flags=lanczos,crop={w}:{h}:(iw-{w})*{F(comp.FocusX)}:(ih-{h})*{F(comp.FocusY)}";
            case FitMode.Fit:
                return $"scale={w}:{h}:force_original_aspect_ratio=decrease:flags=lanczos,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2:color={comp.PadColor}";
            case FitMode.BlurredBackground:
                // The background is blurred at a quarter size (four times cheaper, same look), darkened a little.
                int qw = Even(w / 4.0), qh = Even(h / 4.0);
                return $"split=2[sbg][sfg];[sbg]scale={qw}:{qh}:force_original_aspect_ratio=increase,crop={qw}:{qh},boxblur=8:2,scale={w}:{h}:flags=bicubic,eq=brightness=-0.06[sbgb];" +
                       $"[sfg]scale={w}:{h}:force_original_aspect_ratio=decrease:flags=lanczos[sfgs];[sbgb][sfgs]overlay=(W-w)/2:(H-h)/2";
            case FitMode.Manual:
                var r = comp.Crop!;
                return $"crop={Even(r.Width)}:{Even(r.Height)}:{r.X}:{r.Y},scale={w}:{h}:force_original_aspect_ratio=increase:flags=lanczos,crop={w}:{h}";
            default:
                throw new ArgumentOutOfRangeException(nameof(comp));
        }
    }

    /// <summary>
    /// The look, in a fixed order (the editor previews the same order): white balance, tone curve (shadow lift, highlight
    /// roll), eq, vibrance, split toning, LUT, vignette; then the whole look mixed with the original by its intensity.
    /// </summary>
    public static string? Grade(ColorGrade? g)
    {
        if (g is null || g.IsIdentity)
            return null;
        var parts = new List<string>();
        if (g.TemperatureK != 6500)
            parts.Add($"colortemperature=temperature={F(g.TemperatureK)}:mix=1:pl=1");
        if (g.ShadowLift > 0 || g.HighlightRoll > 0)
            parts.Add($"curves=all='0/{F(g.ShadowLift)} 0.5/0.5 1/{F(1 - g.HighlightRoll)}'");
        if (g.Brightness != 0 || g.Contrast != 1 || g.Saturation != 1 || g.Gamma != 1)
            parts.Add($"eq=brightness={F(g.Brightness)}:contrast={F(g.Contrast)}:saturation={F(g.Saturation)}:gamma={F(g.Gamma)}");
        if (g.Vibrance != 0)
            parts.Add($"vibrance=intensity={F(g.Vibrance)}");
        if (g.ShadowR != 0 || g.ShadowG != 0 || g.ShadowB != 0 || g.HighlightR != 0 || g.HighlightG != 0 || g.HighlightB != 0)
            parts.Add($"colorbalance=rs={F(g.ShadowR)}:gs={F(g.ShadowG)}:bs={F(g.ShadowB)}:rh={F(g.HighlightR)}:gh={F(g.HighlightG)}:bh={F(g.HighlightB)}");
        if (g.LutPath != null)
        {
            string lut = EscapeFilterPath(g.LutPath);
            parts.Add(g.LutIntensity >= 0.999
                ? $"lut3d=file='{lut}':interp=tetrahedral"
                : $"split=2[glo][glu];[glu]lut3d=file='{lut}':interp=tetrahedral[gll];[glo][gll]blend=all_mode=normal:all_opacity={F(g.LutIntensity)}");
        }
        if (g.Vignette > 0)
            parts.Add($"vignette=angle={F(g.Vignette * Math.PI / 3)}");
        if (parts.Count == 0)
            return null;
        string look = string.Join(',', parts);
        // Intensity: the graded picture blended over the original (1 = the full look). The LUT's own split stays inside.
        return g.Intensity >= 0.999 || parts.Any(p => p.Contains("split=", StringComparison.Ordinal))
            ? look
            : $"split=2[gro][grl];[grl]{look}[grg];[gro][grg]blend=all_mode=normal:all_opacity={F(g.Intensity)}";
    }

    /// <summary>A path inside a filter argument: FFmpeg's filter syntax treats \ : ' specially.</summary>
    public static string EscapeFilterPath(string path) =>
        path.Replace("\\", "/").Replace("'", "'\\''").Replace(":", "\\:");

    public static int Even(double v) => Math.Max(2, (int)Math.Round(v / 2.0) * 2);

    /// <summary>The whole delivery chain as one filter_complex string from [0:v:N] to [vout] (and [vmaster]).</summary>
    public static string Build(GraphSpec s)
    {
        var chain = new List<string>();
        if (s.Video.IsInterlaced)
            chain.Add("bwdif=mode=send_frame");
        chain.AddRange(s.ColorFilters);
        if (s.NormalizeToCfr is { } cfr)
            chain.Add($"fps={cfr}");
        if (s.Reduce is { } red)
            chain.Add(red);
        if (s.Denoise)
            chain.Add("hqdn3d=1.5:1.5:6:6");

        string head = $"[0:v:{s.VideoStreamOrdinal}]" + string.Join(',', chain.DefaultIfEmpty("null"));
        string body = s.ComposeFilters;
        if (s.GradeFilters != null)
            body += "," + s.GradeFilters;
        string tail = (s.Sharpen > 0 ? $"cas=strength={F(Math.Clamp(s.Sharpen, 0, 1))}," : "") + "format=yuv420p,setsar=1," + Bt709Frames;

        if (s.Master is not { } master)
            return $"{head},{body},{tail}[vout]";
        // One decode, two encodes: the master at full size, the delivery downsampled from the same frames (no lossy step between).
        return $"{head},{body},split=2[vm][vd];[vm]format=yuv420p,setsar=1,{Bt709Frames}[vmaster];" +
               $"[vd]scale={s.OutW}:{s.OutH}:flags=lanczos,{tail}[vout]";
    }
}

/// <summary>Inputs to <see cref="FilterGraph.Build"/>.</summary>
public sealed record GraphSpec
{
    public required VideoStreamInfo Video { get; init; }
    public int VideoStreamOrdinal { get; init; }
    public IReadOnlyList<string> ColorFilters { get; init; } = [];
    /// <summary>fps=… to make variable timing constant at the source rate (null when already constant).</summary>
    public string? NormalizeToCfr { get; init; }
    /// <summary>The frame-rate reduction (fps=… or a blend then fps=…), or null.</summary>
    public string? Reduce { get; init; }
    public bool Denoise { get; init; }
    public required string ComposeFilters { get; init; }
    public string? GradeFilters { get; init; }
    public double Sharpen { get; init; }
    public int OutW { get; init; }
    public int OutH { get; init; }
    /// <summary>Maximum Quality: the master's size (the composition runs at this size; the delivery is scaled from it).</summary>
    public (int W, int H)? Master { get; init; }
}

/// <summary>Frame-rate reductions: drop to the target, or blend the frames each output frame covers (temporal blur).</summary>
public static class FrameRateReduction
{
    public static string Drop(Rational target) => $"fps={target}";

    /// <summary>
    /// Averages the source frames that fall inside each output frame's time (a 360° shutter from real frames: 120 → 60
    /// blends pairs, 240 → 60 blends four), then keeps one per output frame. Weights are equal, as a real shutter.
    /// </summary>
    public static string Blend(double sourceFps, Rational target)
    {
        int n = Math.Max(1, (int)Math.Round(sourceFps / target.Value));
        if (n == 1)
            return $"fps={target}";
        string weights = string.Join(' ', BlurWeights.Equal(n).Select(w => w.ToString("0.######", CultureInfo.InvariantCulture)));
        return $"tmix=frames={n}:weights='{weights}',fps={target}";
    }
}
