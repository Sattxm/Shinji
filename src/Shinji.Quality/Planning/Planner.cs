// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using Shinji.Quality.Encoding;
using Shinji.Quality.Methods;
using Shinji.Quality.Probe;

namespace Shinji.Quality.Planning;

/// <summary>One tool run of a plan (arguments passed one by one; never a shell string).</summary>
public sealed record PlanStep(string Name, IReadOnlyList<string> Args, bool ReportsProgress)
{
    /// <summary>A motion-blur pass (decoder → blender → encoder) instead of one FFmpeg run.</summary>
    public Blur.BlendSpec? Blend { get; init; }
}

/// <summary>What one output must be once written, checked before it replaces anything (spec §77).</summary>
public sealed record OutputExpectation
{
    public required string WritePath { get; init; }
    public required string Role { get; init; } // "delivery" or "master"
    public string? VideoCodec { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public Rational? Fps { get; init; }
    public bool ExpectAudio { get; init; }
    public double ExpectedDurationSeconds { get; init; }
    /// <summary>Allowed difference in duration (frame and AAC-frame rounding; keyframe snapping for Turbo trims).</summary>
    public double DurationTolerance { get; init; }
    public bool RequireBt709 { get; init; }
    public bool RequireCfr { get; init; }
    public bool RequireH264High { get; init; }
    public bool RequireAac48k { get; init; }
    /// <summary>Turbo: input arguments that select the same source packets, whose SHA-256 must equal the output's video.</summary>
    public IReadOnlyList<string>? SourcePacketInput { get; init; }
}

/// <summary>Exactly what an export will do, why, and how its result will be checked.</summary>
public sealed record ProcessingPlan
{
    public required QualityMethod Method { get; init; }
    public required string RequestedMethodId { get; init; }
    public required IReadOnlyList<string> Explanation { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required IReadOnlyList<PlanStep> Steps { get; init; }
    public required IReadOnlyList<OutputExpectation> Outputs { get; init; }
    public required double ExpectedDurationSeconds { get; init; }
    public required bool ReencodesVideo { get; init; }
    public Rational? OutputFps { get; init; }
    public int OutputWidth { get; init; }
    public int OutputHeight { get; init; }
    public string? Encoder { get; init; }
    /// <summary>Estimated delivery size in bytes when it can be computed (bitrate-limited encodes, pass-through); else null.</summary>
    public long? EstimatedBytes { get; init; }
}

/// <summary>Turns a request and a measured source into a <see cref="ProcessingPlan"/>.</summary>
public static class Planner
{
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static ProcessingPlan Plan(ExportRequest req, SourceReport source, IReadOnlyList<EncoderStatus> encoders, MethodCatalog catalog,
        string deliveryWritePath, string? masterWritePath = null)
    {
        var media = source.Media;
        Validate(req, media);
        var requested = catalog.Get(req.MethodId);
        var explain = new List<string>();
        var warnings = new List<string>();
        var method = requested;

        if (requested.Kind == MethodKind.Auto)
        {
            var turbo = catalog.Get("turbo");
            var reasons = TurboBlockers(turbo, source, req);
            if (reasons.Count == 0)
            {
                method = turbo;
                explain.Add("Auto Quality chose Turbo: the video is already TikTok-compatible and nothing changes the picture, so it is kept exactly as encoded.");
            }
            else
            {
                method = catalog.Get(requested.Fallback ?? "safe60");
                explain.Add($"Auto Quality chose {method.Name}: the video must be re-encoded because " + string.Join("; ", reasons) + ".");
            }
        }
        else if (requested.Kind == MethodKind.Remux)
        {
            var reasons = TurboBlockers(requested, source, req);
            if (reasons.Count > 0)
                throw new SqeException(SqeError.InvalidRequest,
                    $"Turbo keeps the original encoded video, so it cannot be used here: {string.Join("; ", reasons)}. " +
                    $"Choose {catalog.Get(requested.Fallback ?? "safe60").Name}, or Auto Quality to decide.");
        }

        explain.Insert(0, $"Method: {method.Name} {method.Version} ({StatusText(method.Status)}).");
        if (method.IsExperimental)
            warnings.Add($"{method.Name} is experimental: {string.Join(" ", method.Limitations)}");

        return method.Kind == MethodKind.Remux
            ? PlanTurbo(req, source, method, requested, explain, warnings, deliveryWritePath)
            : PlanEncode(req, source, encoders, method, requested, explain, warnings, deliveryWritePath, masterWritePath);
    }

    static void Validate(ExportRequest req, MediaInfo media)
    {
        if (media.Video == null)
            throw new SqeException(SqeError.UnsupportedInput, "This file has no video stream to prepare.");
        if (!req.OutputPath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            throw new SqeException(SqeError.InvalidRequest, "TikTok exports are written as .mp4 files.");
        if (SamePath(req.OutputPath, req.SourcePath) || req.MasterOutputPath != null && SamePath(req.MasterOutputPath, req.SourcePath))
            throw new SqeException(SqeError.InvalidRequest, "The export cannot replace its own source file; originals are never overwritten.");
        if (req.MasterOutputPath != null && SamePath(req.MasterOutputPath, req.OutputPath))
            throw new SqeException(SqeError.InvalidRequest, "The master and the delivery file need different names.");
        req.Trim?.Validate(media.DurationSeconds);
        req.Composition?.Validate();
        req.Grade?.Validate();
        if (req.AudioTrack < 0 || media.Audio.Count > 0 && req.AudioTrack >= media.Audio.Count)
            throw new SqeException(SqeError.InvalidRequest, $"The clip has {media.Audio.Count} audio track(s); track {req.AudioTrack + 1} does not exist.");
        if (req.Sharpen is < 0 or > 1)
            throw new SqeException(SqeError.InvalidRequest, "Sharpening must be between 0 and 1.");
    }

    /// <summary>
    /// The source's real frame rate: measured from packet timestamps, expressed as the container's exact rate when that
    /// agrees (60000/1001 stays exact), else the measured rate rounded (variable-rate sources).
    /// </summary>
    public static Rational SourceRate(SourceReport source)
    {
        var v = source.Media.Video ?? throw new SqeException(SqeError.UnsupportedInput, "The file has no video stream.");
        double measured = source.Timing?.MeasuredFps is > 0 and var m ? m : v.AverageFps.Value;
        bool constant = source.Timing?.IsConstant ?? true;
        Rational rate = constant && v.NominalFps.IsValid && Math.Abs(v.NominalFps.Value - measured) < Math.Max(0.5, measured * 0.01)
            ? v.NominalFps
            : Rational.FromDouble(Math.Round(measured));
        if (constant && v.AverageFps.IsValid && Math.Abs(v.AverageFps.Value - measured) < Math.Abs(rate.Value - measured))
            rate = v.AverageFps;
        return rate;
    }

    public static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>Why the video cannot pass through untouched (empty: it can).</summary>
    public static List<string> TurboBlockers(QualityMethod turbo, SourceReport source, ExportRequest req)
    {
        var r = new List<string>();
        var media = source.Media;
        var v = media.Video!;
        var inp = turbo.Input ?? new InputCompatibility();
        if (req.ChangesPixels(media))
            r.Add(DescribePixelChanges(req, v));
        if (!inp.VideoCodecs.Contains(v.Codec))
            r.Add($"the video codec is {v.Codec}, not H.264/HEVC");
        if (v.PixelFormat == null || !inp.PixelFormats.Contains(v.PixelFormat) || v.BitDepth > 8)
            r.Add($"the picture format is {v.PixelFormat ?? "unknown"} ({v.BitDepth}-bit), not 8-bit 4:2:0");
        if (inp.SdrOnly && v.Color.IsHdr)
            r.Add("the video is HDR and needs converting to SDR");
        if (v.Color.IsFullRange || v.PixelFormat == "yuvj420p")
            r.Add("the video is full range and needs converting to limited range");
        double fps = source.Timing?.MeasuredFps ?? v.AverageFps.Value;
        if (fps > inp.MaxFps + 0.5)
            r.Add($"it is {fps:0} fps, above {inp.MaxFps:0} fps");
        if (source.Timing is { IsConstant: false })
            r.Add("its frame timing is uneven (variable frame rate)");
        int shortSide = Math.Min(v.DisplayWidth, v.DisplayHeight), longSide = Math.Max(v.DisplayWidth, v.DisplayHeight);
        if (shortSide < inp.MinSide || longSide > inp.MaxSide)
            r.Add($"its size {v.DisplayWidth}×{v.DisplayHeight} is outside {inp.MinSide}–{inp.MaxSide} pixels");
        if (v.IsInterlaced)
            r.Add("it is interlaced");
        if (v.Rotation != 0)
            r.Add("it relies on a rotation flag, which some players ignore");
        if (req.TargetFps is { } t && Math.Abs(t.Value - fps) > 0.05)
            r.Add($"a frame rate of {t.Display} fps was chosen");
        return r;
    }

    static string DescribePixelChanges(ExportRequest req, VideoStreamInfo v)
    {
        var what = new List<string>();
        if (req.Composition is { } c && !(c.Width == v.DisplayWidth && c.Height == v.DisplayHeight))
            what.Add($"the picture is framed to {c.Width}×{c.Height} ({c.Mode switch { FitMode.Fill => "fill", FitMode.Fit => "fit", FitMode.BlurredBackground => "blurred background", _ => "manual crop" }})");
        else if (req.Composition is { Mode: FitMode.BlurredBackground or FitMode.Manual })
            what.Add("the picture is recomposed");
        if (req.Grade is { IsIdentity: false })
            what.Add("colours are graded");
        if (req.Sharpen > 0)
            what.Add("sharpening is applied");
        if (req.Denoise)
            what.Add("denoising is applied");
        return string.Join(", ", what);
    }

    /// <summary>
    /// The motion-blur plan: FFmpeg decodes, normalises colour and timing and composes at the output size, writing raw
    /// frames; the blender averages them (never across cuts); a second FFmpeg sharpens if asked, encodes, adds the audio and
    /// writes the MP4. One lossy encode, as every other path.
    /// </summary>
    static ProcessingPlan PlanBlurPass(ExportRequest req, SourceReport source, QualityMethod method, QualityMethod requested,
        List<string> explain, List<string> warnings, string writePath, VideoStreamInfo v, List<string> input, double duration,
        Rational target, string? normalize, List<string> color, string compose, int outW, int outH, VideoCodec codec,
        VideoEncodeSettings settings, RateControl rate, Blur.MotionBlurOptions blur, int decimation, int samples, bool hasAudio, int audioKbps)
    {
        string decodeGraph = FilterGraph.Build(new GraphSpec
        {
            Video = v, ColorFilters = color, NormalizeToCfr = normalize, Reduce = null, Denoise = req.Denoise,
            ComposeFilters = compose, GradeFilters = FilterGraph.Grade(req.Grade), Sharpen = 0, OutW = outW, OutH = outH,
        });
        var decoder = new List<string> { "-hide_banner", "-v", "error", "-nostats" };
        decoder.AddRange(input);
        decoder.AddRange(["-filter_complex", decodeGraph, "-map", "[vout]", "-f", "rawvideo", "-pix_fmt", "yuv420p", "-"]);

        var encoder = new List<string> { "-hide_banner", "-v", "error", "-nostats", "-n",
            "-f", "rawvideo", "-pix_fmt", "yuv420p", "-s", $"{outW}x{outH}", "-framerate", target.ToString(), "-i", "pipe:0" };
        if (hasAudio)
        {
            encoder.AddRange(input.Where(a => a != "-i" && a != req.SourcePath)); // the same trim for the audio
            encoder.AddRange(["-i", req.SourcePath]);
        }
        encoder.AddRange(["-vf", (req.Sharpen > 0 ? $"cas=strength={F(Math.Clamp(req.Sharpen, 0, 1))}," : "") + "format=yuv420p," + FilterGraph.Bt709Frames]);
        encoder.AddRange(["-map", "0:v:0"]);
        if (hasAudio)
            encoder.AddRange(["-map", $"1:a:{req.AudioTrack}"]);
        encoder.AddRange(EncoderArgs.Build(settings, outW, outH, target.Value));
        encoder.AddRange(["-fps_mode", "cfr", "-r", target.ToString(),
            "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv"]);
        if (hasAudio)
            encoder.AddRange(AudioEncode(audioKbps));
        encoder.AddRange(ContainerTail(req, writePath));

        var config = new Blur.BlendConfig(outW, outH, decimation, samples, blur.Weighting, blur.SceneCutProtection ? 0.12 : 0);
        long expectedFrames = (long)Math.Round(duration * target.Value);
        explain.Add($"Motion blur (Fast): {samples} real frame(s) blended into each output frame " +
                    (decimation > 1 ? $"({F(blur.ShutterAngle)}° shutter)" : "(in place)") +
                    $", {blur.Weighting} weights{(blur.SceneCutProtection ? ", never across scene cuts" : "")}. Static areas such as a HUD stay sharp; very fast motion can show ghosting.");
        explain.Add($"Encoder: {settings.Encoder.DisplayName}, " + (rate.Quality is { } q ? $"constant quality {F(q)}{(rate.MaxKbps is { } mx ? $" capped at {mx / 1000.0:0.#} Mbit/s" : "")}" : $"{rate.AverageKbps / 1000.0:0.#} Mbit/s") + ".");
        explain.Add(hasAudio ? $"Audio: track {req.AudioTrack + 1} encoded to AAC-LC {audioKbps} kbit/s, 48 kHz stereo." : "Audio: none in the source.");
        explain.Add("Container: MP4 with its index at the front (fast start)" + (req.StripMetadata ? "; editing tags removed." : "."));
        var spec = new Blur.BlendSpec(decoder, encoder, config, expectedFrames);
        return new ProcessingPlan
        {
            Method = method,
            RequestedMethodId = requested.Id,
            Explanation = explain,
            Warnings = warnings,
            Steps = [new PlanStep("motion-blur", decoder, ReportsProgress: true) { Blend = spec }],
            Outputs =
            [
                new OutputExpectation
                {
                    WritePath = writePath, Role = "delivery", VideoCodec = codec switch { VideoCodec.Hevc => "hevc", VideoCodec.Av1 => "av1", _ => "h264" },
                    Width = outW, Height = outH, Fps = target, ExpectAudio = hasAudio, ExpectedDurationSeconds = duration,
                    DurationTolerance = Math.Max(2 / target.Value * Math.Max(1, decimation), 0.1),
                    RequireBt709 = true, RequireCfr = true, RequireH264High = codec == VideoCodec.H264, RequireAac48k = hasAudio,
                },
            ],
            ExpectedDurationSeconds = duration,
            ReencodesVideo = true,
            OutputFps = target,
            OutputWidth = outW,
            OutputHeight = outH,
            Encoder = settings.Encoder.Name,
        };
    }

    static string StatusText(MethodStatus s) => s switch
    {
        MethodStatus.StableLocal => "stable local processing",
        MethodStatus.PlatformTested => "platform-tested",
        MethodStatus.Experimental => "experimental",
        MethodStatus.NeedsVerification => "needs verification",
        MethodStatus.Deprecated => "deprecated",
        _ => "failed",
    };

    static (List<string> Input, double Start, double Duration) InputArgs(ExportRequest req, MediaInfo media)
    {
        var a = new List<string>();
        double start = req.Trim?.StartSeconds ?? 0;
        double end = req.Trim?.EndSeconds is { } e ? Math.Min(e, media.DurationSeconds > 0 ? media.DurationSeconds : e) : media.DurationSeconds;
        double duration = Math.Max(0, end - start);
        if (start > 0)
            a.AddRange(["-ss", F(start)]);
        if (req.Trim?.EndSeconds != null)
            a.AddRange(["-t", F(duration)]);
        a.AddRange(["-i", req.SourcePath]);
        return (a, start, duration);
    }

    static List<string> Head() => ["-hide_banner", "-v", "error", "-nostats", "-progress", "pipe:1", "-n"];

    static List<string> ContainerTail(ExportRequest req, string path)
    {
        var a = new List<string>();
        if (req.StripMetadata)
            a.AddRange(["-map_metadata", "-1", "-map_chapters", "-1"]);
        a.AddRange(["-movflags", "+faststart", "-f", "mp4", path]);
        return a;
    }

    static List<string> AudioEncode(int kbps) =>
        ["-c:a", "aac", "-b:a", $"{kbps}k", "-ar", "48000", "-ac", "2"];

    // ---------------------------------------------------------------- Turbo

    static ProcessingPlan PlanTurbo(ExportRequest req, SourceReport source, QualityMethod method, QualityMethod requested,
        List<string> explain, List<string> warnings, string writePath)
    {
        var media = source.Media;
        var v = media.Video!;
        var (input, start, duration) = InputArgs(req, media);
        if (req.Trim != null)
            explain.Add($"Trim without re-encoding starts at the keyframe at or before {F(start)} s; the exact start is reported after export.");
        var args = Head();
        args.AddRange(input);
        args.AddRange(["-map", "0:v:0"]);
        bool hasAudio = media.Audio.Count > 0;
        if (hasAudio)
            args.AddRange(["-map", $"0:a:{req.AudioTrack}"]);
        args.AddRange(["-c:v", "copy", "-tag:v", v.Codec == "hevc" ? "hvc1" : "avc1"]);
        explain.Add($"Video: the original {v.Codec.ToUpperInvariant()} stream is copied unchanged ({v.DisplayWidth}×{v.DisplayHeight}, {(source.Timing?.MeasuredFps ?? v.AverageFps.Value):0.##} fps); its packets are hashed afterwards to prove it.");
        if (hasAudio)
        {
            var a = media.Audio[req.AudioTrack];
            bool copy = a.IsAacLc && a.Channels is 1 or 2 && a.SampleRate is 44100 or 48000 && req.Trim == null;
            if (copy)
            {
                args.AddRange(["-c:a", "copy"]);
                explain.Add($"Audio: track {req.AudioTrack + 1}{(a.Title is { } t ? $" ({t})" : "")} copied unchanged (AAC-LC, {a.SampleRate} Hz).");
            }
            else
            {
                args.AddRange(AudioEncode(method.Params.AudioKbps));
                explain.Add($"Audio: track {req.AudioTrack + 1} ({a.Codec}{(req.Trim != null ? ", trimmed" : "")}) converted to AAC-LC {method.Params.AudioKbps} kbit/s, 48 kHz stereo; the video is still untouched.");
            }
        }
        args.AddRange(["-avoid_negative_ts", "make_zero"]);
        args.AddRange(ContainerTail(req, writePath));
        explain.Add("Container: MP4 with its index at the front (fast start)" + (req.StripMetadata ? "; editing tags removed." : "."));
        double fps = source.Timing?.MeasuredFps ?? v.AverageFps.Value;
        double frame = fps > 0 ? 1 / fps : 0.04;
        long? estimate = media.VideoBitRateOrOverall is { } br && duration > 0 ? (long)(br / 8.0 * duration) : null;
        return new ProcessingPlan
        {
            Method = method,
            RequestedMethodId = requested.Id,
            Explanation = explain,
            Warnings = warnings,
            Steps = [new PlanStep("remux", args, ReportsProgress: true)],
            Outputs =
            [
                new OutputExpectation
                {
                    WritePath = writePath, Role = "delivery", VideoCodec = v.Codec, Width = v.Width, Height = v.Height,
                    ExpectAudio = hasAudio, ExpectedDurationSeconds = duration,
                    // a copy cut starts at a keyframe: up to one keyframe interval longer than asked
                    DurationTolerance = req.Trim != null ? Math.Max(10.0, frame * 2) : Math.Max(frame * 2, 0.1),
                    SourcePacketInput = req.Trim == null ? ["-i", req.SourcePath] : null,
                },
            ],
            ExpectedDurationSeconds = duration,
            ReencodesVideo = false,
            OutputFps = v.AverageFps,
            OutputWidth = v.DisplayWidth,
            OutputHeight = v.DisplayHeight,
            Encoder = "copy",
            EstimatedBytes = estimate,
        };
    }

    // ---------------------------------------------------------------- Encode / Master

    static ProcessingPlan PlanEncode(ExportRequest req, SourceReport source, IReadOnlyList<EncoderStatus> encoders, QualityMethod method,
        QualityMethod requested, List<string> explain, List<string> warnings, string writePath, string? masterWritePath)
    {
        var media = source.Media;
        var v = media.Video!;
        var p = method.Params;
        var (input, _, duration) = InputArgs(req, media);

        // Frame rate: the source's own, never raised by repeating frames, capped by the method.
        bool constant = source.Timing?.IsConstant ?? true;
        Rational srcRate = SourceRate(source);
        Rational target = req.TargetFps ?? srcRate;
        if (target.Value > srcRate.Value * 1.001)
            throw new SqeException(SqeError.InvalidRequest,
                $"The source has {srcRate.Display} fps. Shinji does not repeat frames to reach {target.Display} fps; choose AI frame interpolation for real in-between frames.");
        if (target.Value > p.FpsCap + 0.01)
            target = Rational.FromDouble(p.FpsCap);
        string? normalize = constant ? null : $"{srcRate}";
        string? reduce = null;
        var blur = req.MotionBlur;
        int blurDecimation = 1, blurSamples = 1;
        if (blur != null)
        {
            blur.Validate();
            if (method.Kind == MethodKind.Master)
                throw new SqeException(SqeError.InvalidRequest, "Motion blur with Maximum Quality is not available yet; use Studio or Safe 60.");
            // The blender decimates: it needs a whole number of source frames per output frame (144 → 120 first, then 2 → 1).
            blurDecimation = Math.Max(1, (int)Math.Floor(srcRate.Value / target.Value + 1e-6));
            var blendRate = new Rational(target.Num * blurDecimation, target.Den);
            if (!constant || Math.Abs(blendRate.Value - srcRate.Value) > 0.001)
                normalize = blendRate.ToString();
            blurSamples = blurDecimation > 1
                ? Blur.BlurWeights.SamplesForShutter(blendRate.Value, target.Value, blur.ShutterAngle)
                : blur.InPlaceFrames;
        }
        else if (target.Value < srcRate.Value * 0.999)
            reduce = req.HighFps == HighFpsHandling.Blend ? FrameRateReduction.Blend(srcRate.Value, target) : FrameRateReduction.Drop(target);
        if (blur != null)
            explain.Add(blurDecimation > 1
                ? $"Frame rate: {srcRate.Display} → {target.Display} fps by the motion-blur pass ({blurDecimation} source frames per output frame)."
                : $"Frame rate: {target.Display} fps kept{(constant ? "" : " and made constant")}.");
        else explain.Add(reduce == null
            ? $"Frame rate: {target.Display} fps kept{(constant ? "" : " and made constant (the source's timing was uneven)")}."
            : $"Frame rate: {srcRate.Display} → {target.Display} fps by {(req.HighFps == HighFpsHandling.Blend ? "blending the frames each output frame covers (natural motion blur from real frames)" : "keeping evenly spaced frames")}.");
        if (target.Value > 60.01)
            warnings.Add($"The output is {target.Display} fps, above the 60 fps TikTok documents for uploads; delivery at this rate is not verified.");

        // Colour.
        var color = FilterGraph.ColorToBt709(v, out string? colorNote);
        explain.Add("Colour: " + (colorNote ?? "already SDR BT.709, limited range;") + " the output is tagged BT.709.");

        // Composition and the master's size.
        string compose = FilterGraph.Compose(req.Composition, v, p.Width, p.Height, out int outW, out int outH);
        (int W, int H)? masterSize = null;
        if (method.Kind == MethodKind.Master)
        {
            int srcShort = Math.Min(v.DisplayWidth, v.DisplayHeight), delShort = Math.Min(outW, outH);
            int capShort = Math.Min(p.MasterWidth ?? outW, p.MasterHeight ?? outH);
            int masterShort = new[] { 2160, 1440 }.FirstOrDefault(s => s <= capShort && srcShort >= s && s > delShort);
            double f = masterShort > 0 ? (double)masterShort / delShort : 1;
            masterSize = (FilterGraph.Even(outW * f), FilterGraph.Even(outH * f));
            compose = req.Composition is { } c
                ? FilterGraph.Compose(c with { Width = masterSize.Value.W, Height = masterSize.Value.H }, v, 0, 0, out _, out _)
                : FilterGraph.Compose(null, v, masterSize.Value.W, masterSize.Value.H, out _, out _);
            explain.Add(f > 1
                ? $"Master: {masterSize.Value.W}×{masterSize.Value.H} from the {v.DisplayWidth}×{v.DisplayHeight} source; the delivery file is downsampled from the same frames (high-quality supersampling)."
                : $"Master: {masterSize.Value.W}×{masterSize.Value.H} (the source is not large enough for a bigger master without upscaling; AI upscaling is a separate, optional step).");
        }
        explain.Add(req.Composition is { } comp
            ? $"Frame: {comp.Width}×{comp.Height}, {comp.Mode switch { FitMode.Fill => "filled and cropped", FitMode.Fit => $"fitted with {comp.PadColor} bars", FitMode.BlurredBackground => "fitted over a blurred background", _ => "manual crop" }} (Lanczos scaling)."
            : $"Frame: {outW}×{outH}, the source's framing kept (no crop, no bars).");
        if (req.Grade is { IsIdentity: false })
            explain.Add("Grading: applied as previewed.");
        if (req.Denoise)
            explain.Add("Denoise: mild (hqdn3d) before scaling.");
        if (req.Sharpen > 0)
            explain.Add($"Sharpening: contrast-adaptive, strength {F(req.Sharpen)}, after the final scale.");

        string graph = FilterGraph.Build(new GraphSpec
        {
            Video = v,
            ColorFilters = color,
            NormalizeToCfr = normalize,
            Reduce = reduce,
            Denoise = req.Denoise,
            ComposeFilters = compose,
            GradeFilters = FilterGraph.Grade(req.Grade),
            Sharpen = req.Sharpen,
            OutW = outW,
            OutH = outH,
            Master = masterSize,
        });

        // Encoder: quality-first methods use the CPU encoder unless one was chosen; Safe 60 takes working hardware.
        var codec = p.Codec switch { "hevc" => VideoCodec.Hevc, "av1" => VideoCodec.Av1, _ => VideoCodec.H264 };
        bool preferHw = req.PreferHardware && method.Id == "safe60";
        var encoder = EncoderCatalog.Choose(encoders, codec, req.PreferredEncoder, preferHw, out string? encNote)
            ?? throw new SqeException(SqeError.EncoderUnavailable, $"No working {codec} encoder was found in this FFmpeg.");
        if (encNote != null)
            warnings.Add(encNote);
        var rate = p.AverageKbps is { } avg ? RateControl.Bitrate(avg, p.MaxKbps ?? avg) : RateControl.ConstantQuality(p.Quality ?? 18, p.MaxKbps);
        var settings = new VideoEncodeSettings
        {
            Encoder = encoder, Rate = rate, Preset = encoder.IsHardware ? null : p.Preset, KeyframeSeconds = p.KeyframeSeconds,
            DarkSceneBias = p.DarkSceneBias,
        };
        explain.Add($"Encoder: {encoder.DisplayName}, " + (rate.Quality is { } q ? $"constant quality {F(q)}{(rate.MaxKbps is { } mx ? $" capped at {mx / 1000.0:0.#} Mbit/s" : "")}" : $"{rate.AverageKbps / 1000.0:0.#} Mbit/s") +
                    $"{(settings.Preset != null ? $", preset {settings.Preset}" : "")}, keyframe every {F(p.KeyframeSeconds)} s{(settings.DarkSceneBias ? ", dark-scene aware quantisation" : "")}.");

        bool hasAudio = media.Audio.Count > 0;
        if (blur != null)
            return PlanBlurPass(req, source, method, requested, explain, warnings, writePath, v, input, duration, target, normalize, color, compose,
                outW, outH, codec, settings, rate, blur, blurDecimation, blurSamples, hasAudio, p.AudioKbps);
        var args = Head();
        args.AddRange(input);
        args.AddRange(["-filter_complex", graph]);
        var outputs = new List<OutputExpectation>();
        var colorTags = new List<string> { "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv" };
        double frame = 1 / target.Value;
        double tolerance = Math.Max(frame * 2, 0.1);

        void AddOutput(string label, VideoEncodeSettings s, int w, int h, int audioKbps, string path, string role)
        {
            args.AddRange(["-map", label]);
            if (hasAudio)
                args.AddRange(["-map", $"0:a:{req.AudioTrack}"]);
            args.AddRange(EncoderArgs.Build(s, w, h, target.Value));
            args.AddRange(["-fps_mode", "cfr", "-r", target.ToString()]);
            args.AddRange(colorTags);
            if (hasAudio)
                args.AddRange(AudioEncode(audioKbps));
            args.AddRange(ContainerTail(req, path));
            outputs.Add(new OutputExpectation
            {
                WritePath = path, Role = role, VideoCodec = codec switch { VideoCodec.Hevc => "hevc", VideoCodec.Av1 => "av1", _ => "h264" },
                Width = w, Height = h, Fps = target, ExpectAudio = hasAudio, ExpectedDurationSeconds = duration, DurationTolerance = tolerance,
                RequireBt709 = true, RequireCfr = true, RequireH264High = codec == VideoCodec.H264, RequireAac48k = hasAudio,
            });
        }

        if (masterSize is { } ms)
        {
            if (masterWritePath == null)
                throw new SqeException(SqeError.InvalidRequest, "Maximum Quality needs a path for its archive master.");
            var masterSettings = settings with
            {
                Rate = RateControl.ConstantQuality(p.MasterQuality ?? 12),
                Preset = encoder.IsHardware ? null : p.MasterPreset ?? p.Preset,
            };
            AddOutput("[vmaster]", masterSettings, ms.W, ms.H, 320, masterWritePath, "master");
            explain.Add($"Master encode: constant quality {F(p.MasterQuality ?? 12)} (visually transparent), no bitrate cap.");
        }
        AddOutput("[vout]", settings, outW, outH, p.AudioKbps, writePath, "delivery");
        if (hasAudio)
        {
            var a = media.Audio[req.AudioTrack];
            explain.Add($"Audio: track {req.AudioTrack + 1}{(a.Title is { } t ? $" ({t})" : "")} encoded to AAC-LC {p.AudioKbps} kbit/s, 48 kHz stereo.");
        }
        else
            explain.Add("Audio: none in the source.");
        explain.Add("Container: MP4 with its index at the front (fast start)" + (req.StripMetadata ? "; editing tags removed." : "."));

        long? estimate = rate.AverageKbps is { } kb ? (long)((kb + (hasAudio ? p.AudioKbps : 0)) * 1000 / 8.0 * duration) : null;
        return new ProcessingPlan
        {
            Method = method,
            RequestedMethodId = requested.Id,
            Explanation = explain,
            Warnings = warnings,
            Steps = [new PlanStep(method.Kind == MethodKind.Master ? "master+delivery" : "encode", args, ReportsProgress: true)],
            Outputs = outputs,
            ExpectedDurationSeconds = duration,
            ReencodesVideo = true,
            OutputFps = target,
            OutputWidth = outW,
            OutputHeight = outH,
            Encoder = encoder.Name,
            EstimatedBytes = estimate,
        };
    }
}
