// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Probe;

/// <summary>Measured frame timing: whether frames come at a steady rate, and how many of them actually differ.</summary>
/// <param name="FrameCount">Video packets read.</param>
/// <param name="MeasuredFps">Frames per second from the timestamps (frames / span).</param>
/// <param name="MedianIntervalMs">The usual gap between frames.</param>
/// <param name="IrregularShare">Share of gaps more than 10% away from the usual one (0 for constant frame rate).</param>
/// <param name="UniqueFps">Frames per second that actually differ from the one before (null when not measured).</param>
public sealed record FrameTiming(int FrameCount, double MeasuredFps, double MedianIntervalMs, double MinIntervalMs, double MaxIntervalMs,
    double IrregularShare, double? UniqueFps)
{
    /// <summary>Constant frame rate: nearly every gap is the usual one (a few stray gaps at cuts are tolerated).</summary>
    public bool IsConstant => IrregularShare < 0.02;

    /// <summary>
    /// Mostly repeated frames: a 60 fps file whose picture changes only 30 times a second (an editor's or a recorder's
    /// duplicates). Interpolation can then create the missing motion; re-encoding at 60 keeps nothing extra.
    /// </summary>
    public bool HasManyDuplicates => UniqueFps is { } u && u < MeasuredFps * 0.85;
}

public enum RecommendationKind { Info, Suggest, Warning }

/// <summary>One plain-language finding about a source, with the method or option it points to.</summary>
public sealed record Recommendation(string Id, RecommendationKind Kind, string Message, string? SuggestedMethod = null);

/// <summary>A source measured and explained: what it is, and what would actually help it.</summary>
public sealed record SourceReport(MediaInfo Media, FrameTiming? Timing, IReadOnlyList<Recommendation> Recommendations);

/// <summary>Measures frame timing and duplicates, and turns a probe into recommendations people can read.</summary>
public static class SourceAnalysis
{
    /// <summary>Probes the file, measures its frame timing (and, when asked, its unique frames) and recommends.</summary>
    public static async Task<SourceReport> AnalyzeAsync(string path, bool measureUniqueFrames = true, CancellationToken ct = default, FfTools? tools = null)
    {
        tools ??= FfTools.Require();
        var media = await MediaProbe.ProbeAsync(path, ct, tools).ConfigureAwait(false);
        FrameTiming? timing = null;
        if (media.Video != null)
        {
            timing = await MeasureTimingAsync(path, ct, tools).ConfigureAwait(false);
            if (measureUniqueFrames && timing != null)
                timing = timing with { UniqueFps = await MeasureUniqueFpsAsync(path, media.DurationSeconds, ct, tools).ConfigureAwait(false) };
        }
        return new SourceReport(media, timing, Recommend(media, timing));
    }

    /// <summary>Frame timing from the video packets' presentation times (no decoding: fast even on long recordings).</summary>
    public static async Task<FrameTiming?> MeasureTimingAsync(string path, CancellationToken ct = default, FfTools? tools = null)
    {
        tools ??= FfTools.Require();
        var pts = new List<double>();
        var result = await ToolRunner.RunAsync(tools.FFprobe,
            ["-v", "error", "-select_streams", "v:0", "-show_entries", "packet=pts_time", "-of", "csv=p=0", "--", path], ct,
            onStdOutLine: line =>
            {
                string v = line.Trim().TrimEnd(',');
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double t))
                    pts.Add(t);
            }).ConfigureAwait(false);
        if (!result.Ok || pts.Count < 2)
            return null;
        return FromTimestamps(pts);
    }

    /// <summary>Frame timing from presentation times in seconds (any order: B-frames arrive out of order).</summary>
    public static FrameTiming FromTimestamps(IReadOnlyList<double> presentationTimes)
    {
        var sorted = presentationTimes.Order().ToArray();
        var gaps = new double[sorted.Length - 1];
        for (int i = 1; i < sorted.Length; i++)
            gaps[i - 1] = sorted[i] - sorted[i - 1];
        var ordered = gaps.Order().ToArray();
        double median = ordered[ordered.Length / 2];
        int irregular = median <= 0 ? gaps.Length : gaps.Count(g => Math.Abs(g - median) > median * 0.10);
        double span = sorted[^1] - sorted[0];
        // frames / span counts the last frame's own duration as one usual gap
        double fps = span + median > 0 ? sorted.Length / (span + median) : 0;
        return new FrameTiming(sorted.Length, fps, median * 1000, ordered[0] * 1000, ordered[^1] * 1000, (double)irregular / gaps.Length, null);
    }

    /// <summary>
    /// Frames that differ from the previous kept frame (FFmpeg's mpdecimate), per second. Decodes the whole video once,
    /// at low priority; for long files this takes a while, so the window runs it in the background.
    /// </summary>
    public static async Task<double?> MeasureUniqueFpsAsync(string path, double durationSeconds, CancellationToken ct = default, FfTools? tools = null)
    {
        tools ??= FfTools.Require();
        if (durationSeconds <= 0)
            return null;
        long lastFrame = -1;
        var result = await ToolRunner.RunAsync(tools.FFmpeg,
            ["-hide_banner", "-nostats", "-v", "error", "-i", path, "-map", "0:v:0", "-vf", "mpdecimate", "-fps_mode", "vfr",
             "-f", "null", "-progress", "pipe:1", "-"], ct,
            onStdOutLine: line =>
            {
                if (line.StartsWith("frame=", StringComparison.Ordinal) && long.TryParse(line.AsSpan(6), out long f))
                    lastFrame = f;
            }, priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        return result.Ok && lastFrame >= 0 ? lastFrame / durationSeconds : null;
    }

    /// <summary>What would help this source, in plain words (spec §56).</summary>
    public static IReadOnlyList<Recommendation> Recommend(MediaInfo media, FrameTiming? timing)
    {
        var list = new List<Recommendation>();
        var v = media.Video;
        if (v == null)
        {
            list.Add(new("no-video", RecommendationKind.Warning, "This file has no video stream; TikTok needs a video."));
            return list;
        }
        double fps = timing?.MeasuredFps is > 0 and var m ? m : v.AverageFps.Value;
        int shortSide = Math.Min(v.DisplayWidth, v.DisplayHeight);

        if (v.Color.IsHdr)
            list.Add(new("hdr", RecommendationKind.Suggest,
                $"This is HDR video ({(v.Color.IsHlg ? "HLG" : "PQ/HDR10")}). TikTok shows SDR best, so Shinji converts it to SDR BT.709 with tone mapping; " +
                "Turbo (no re-encode) is not available for HDR.", "safe60"));
        else if (v.Color.IsFullRange)
            list.Add(new("full-range", RecommendationKind.Suggest,
                "The video uses full-range colour (common in screen recordings). Shinji converts it to the limited range TikTok expects, so blacks are not washed out.", "safe60"));
        else if (v.Color.IsBt601)
            list.Add(new("bt601", RecommendationKind.Info, "The colours are tagged BT.601; Shinji converts them to BT.709 when it re-encodes."));
        else if (v.Color.IsUntagged)
            list.Add(new("untagged", RecommendationKind.Info,
                "The video does not say which colour standard it uses. Shinji treats HD video as BT.709 (and SD as BT.601) and tags the output correctly."));

        if (timing is { IsConstant: false })
            list.Add(new("vfr", RecommendationKind.Suggest,
                $"Frames arrive at an uneven rate ({timing.IrregularShare:P0} of gaps differ). Shinji re-times it to a constant {Rational.FromDouble(Math.Round(fps)).Display} fps when it re-encodes, which plays more smoothly after upload.", "safe60"));

        if (timing is { HasManyDuplicates: true, UniqueFps: { } unique })
            list.Add(new("duplicates", RecommendationKind.Suggest,
                $"Only about {unique:0} of the {fps:0} frames each second are new pictures; the rest repeat. Re-encoding keeps nothing extra; " +
                "AI frame interpolation (RIFE) can create real in-between frames if you want smoother motion."));

        if (fps > 0 && fps < 50)
            list.Add(new("low-fps", RecommendationKind.Info,
                $"The clip is {fps:0.##} fps. Shinji keeps it at that rate unless you choose interpolation; repeating frames to reach 60 adds no smoothness."));
        else if (fps > 61)
            list.Add(new("high-fps", RecommendationKind.Suggest,
                $"The clip is {fps:0} fps. TikTok's documented upload range ends at 60 fps, so Safe 60 converts it to 60; you can blend the extra frames into natural motion blur instead of dropping them.", "safe60"));
        else if (fps >= 50)
            list.Add(new("genuine-60", RecommendationKind.Info, "The clip already has 60 fps motion; Shinji preserves it and does not interpolate."));

        if (shortSide > 0 && shortSide < 720)
            list.Add(new("low-res", RecommendationKind.Suggest,
                $"The video is {v.DisplayWidth}×{v.DisplayHeight}. AI upscaling (Real-ESRGAN) can restore detail before the 1080×1920 export; plain resizing only enlarges blur.", "max"));
        else if (shortSide >= 1440)
            list.Add(new("high-res", RecommendationKind.Info,
                "The source is above 1080p. Studio downsamples it with a high-quality filter, which usually looks sharper than a 1080p recording.", "studio"));

        if (v.IsInterlaced)
            list.Add(new("interlaced", RecommendationKind.Warning, "The video is interlaced; Shinji de-interlaces it when it re-encodes."));
        if (v.Codec is not ("h264" or "hevc"))
            list.Add(new("codec", RecommendationKind.Info, $"The video codec is {v.Codec}; TikTok takes H.264 best, so the video is re-encoded."));
        if (!v.Is420 || v.BitDepth > 8)
            list.Add(new("pixfmt", RecommendationKind.Info, $"The picture format is {v.PixelFormat} ({v.BitDepth}-bit); TikTok expects 8-bit 4:2:0, so the video is re-encoded once."));
        if (media.Audio.Count > 1)
            list.Add(new("multi-audio", RecommendationKind.Info,
                $"The clip has {media.Audio.Count} audio tracks. TikTok plays one, so Shinji uses track 1 (in Shinji and OBS recordings that is the full mix; the others add up to it) unless you pick another."));
        if (media.FirstAudio is { } a && !a.IsAacLc)
            list.Add(new("audio-codec", RecommendationKind.Info, $"The audio is {a.Codec}; Shinji converts only the audio to AAC, which keeps the video untouched in Turbo."));
        if (media.Audio.Count == 0)
            list.Add(new("no-audio", RecommendationKind.Info, "The clip has no audio track."));
        return list;
    }
}
