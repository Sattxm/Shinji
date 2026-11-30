// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;

namespace Shinji.Quality.Encoding;

/// <summary>
/// How bits are spent. Exactly one mode per encode (spec §63: incompatible rate controls are never combined):
/// a constant quality (CRF for x264/x265/SVT-AV1, CQ for NVENC, QVBR for AMF, ICQ for QSV) optionally capped by a
/// VBV peak, or an average bitrate with a peak.
/// </summary>
public sealed record RateControl
{
    /// <summary>Constant quality; lower is better. Mapped per encoder family (CRF 18 ≈ CQ 19 ≈ ICQ 20).</summary>
    public double? Quality { get; init; }
    /// <summary>Average bitrate in kbit/s (two-pass is not used: one pass with look-ahead is the standard for these lengths).</summary>
    public int? AverageKbps { get; init; }
    /// <summary>Peak bitrate in kbit/s (VBV maxrate); with <see cref="Quality"/> it caps spikes ("capped CRF").</summary>
    public int? MaxKbps { get; init; }
    /// <summary>VBV buffer in kbit (default two seconds at the peak).</summary>
    public int? BufferKbits { get; init; }

    public static RateControl ConstantQuality(double q, int? maxKbps = null) => new() { Quality = q, MaxKbps = maxKbps };
    public static RateControl Bitrate(int averageKbps, int maxKbps) => new() { AverageKbps = averageKbps, MaxKbps = maxKbps };

    public void Validate()
    {
        if (Quality is null == AverageKbps is null)
            throw new SqeException(SqeError.InvalidRequest, "A rate control needs exactly one of a constant quality or an average bitrate.");
        if (MaxKbps is { } max && AverageKbps is { } avg && max < avg)
            throw new SqeException(SqeError.InvalidRequest, "The peak bitrate cannot be lower than the average bitrate.");
    }
}

/// <summary>Everything about the video encode except the picture itself.</summary>
public sealed record VideoEncodeSettings
{
    public required EncoderInfo Encoder { get; init; }
    public required RateControl Rate { get; init; }
    /// <summary>Speed/quality trade-off in the encoder's own words: x264 "slow", NVENC "p6", QSV "slower", SVT-AV1 "6".</summary>
    public string? Preset { get; init; }
    /// <summary>Keyframe interval in seconds (TikTok-friendly: 2).</summary>
    public double KeyframeSeconds { get; init; } = 2;
    public int BFrames { get; init; } = 3;
    /// <summary>x264 adaptive quantisation mode 3 (auto-variance with dark-scene bias): keeps shadow detail (Dead by Daylight).</summary>
    public bool DarkSceneBias { get; init; }
    /// <summary>x264/x265 tune ("film", "animation", "grain"); null for none.</summary>
    public string? Tune { get; init; }
}

/// <summary>Turns <see cref="VideoEncodeSettings"/> into FFmpeg arguments for the chosen encoder family.</summary>
public static class EncoderArgs
{
    static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Output arguments for the video stream (after the filters), for one output size and frame rate.</summary>
    public static List<string> Build(VideoEncodeSettings s, int width, int height, double fps)
    {
        s.Rate.Validate();
        var a = new List<string> { "-c:v", s.Encoder.Name };
        int gop = Math.Max(1, (int)Math.Round(fps * s.KeyframeSeconds));
        int buffer = s.Rate.BufferKbits ?? (s.Rate.MaxKbps is { } m ? m * 2 : 0);
        switch (s.Encoder.Family)
        {
            case EncoderFamily.X264:
                a.AddRange(["-preset", s.Preset ?? "slow", "-profile:v", "high", "-level:v", CodecLevels.H264(width, height, fps)]);
                if (s.Tune != null)
                    a.AddRange(["-tune", s.Tune]);
                AddQualityOrBitrate(a, s.Rate, "-crf", s.Rate.Quality, buffer);
                var x264 = new List<string> { $"keyint={gop}", $"min-keyint={Math.Max(1, gop / 2)}", $"bframes={s.BFrames}" };
                if (s.DarkSceneBias)
                    x264.Add("aq-mode=3");
                a.AddRange(["-x264-params", string.Join(':', x264)]);
                break;
            case EncoderFamily.X265:
                a.AddRange(["-preset", s.Preset ?? "slow", "-profile:v", "main", "-tag:v", "hvc1"]);
                if (s.Tune != null)
                    a.AddRange(["-tune", s.Tune]);
                AddQualityOrBitrate(a, s.Rate, "-crf", s.Rate.Quality, buffer);
                a.AddRange(["-x265-params", $"keyint={gop}:min-keyint={Math.Max(1, gop / 2)}:bframes={s.BFrames}:log-level=error"]);
                break;
            case EncoderFamily.SvtAv1:
                a.AddRange(["-preset", s.Preset ?? "6", "-g", gop.ToString(CultureInfo.InvariantCulture)]);
                AddQualityOrBitrate(a, s.Rate, "-crf", s.Rate.Quality is { } q ? Math.Round(q * 1.6) : null, buffer);
                break;
            case EncoderFamily.Nvenc:
                a.AddRange(["-preset", s.Preset ?? "p6", "-tune", "hq", "-spatial-aq", "1", "-temporal-aq", "1", "-rc-lookahead", "32",
                    "-bf", s.BFrames.ToString(CultureInfo.InvariantCulture), "-g", gop.ToString(CultureInfo.InvariantCulture)]);
                if (s.Encoder.Codec == VideoCodec.H264)
                    a.AddRange(["-profile:v", "high"]);
                else if (s.Encoder.Codec == VideoCodec.Hevc)
                    a.AddRange(["-profile:v", "main", "-tag:v", "hvc1"]);
                if (s.Rate.Quality is { } cq)
                {
                    a.AddRange(["-rc", "vbr", "-cq", F(cq + 1), "-b:v", "0"]);
                    if (s.Rate.MaxKbps is { } max)
                        a.AddRange(["-maxrate", $"{max}k", "-bufsize", $"{buffer}k"]);
                }
                else
                    a.AddRange(["-rc", "vbr", "-b:v", $"{s.Rate.AverageKbps}k", "-maxrate", $"{s.Rate.MaxKbps ?? s.Rate.AverageKbps}k", "-bufsize", $"{buffer}k"]);
                break;
            case EncoderFamily.Amf:
                a.AddRange(["-quality", "quality", "-g", gop.ToString(CultureInfo.InvariantCulture)]);
                if (s.Encoder.Codec == VideoCodec.H264)
                    a.AddRange(["-profile:v", "high"]);
                else if (s.Encoder.Codec == VideoCodec.Hevc)
                    a.AddRange(["-tag:v", "hvc1"]);
                if (s.Rate.Quality is { } qv)
                {
                    a.AddRange(["-rc", "qvbr", "-qvbr_quality_level", F(Math.Clamp(51 - (qv + 2), 1, 51))]);
                    if (s.Rate.MaxKbps is { } max)
                        a.AddRange(["-maxrate", $"{max}k", "-bufsize", $"{buffer}k"]);
                }
                else
                    a.AddRange(["-rc", "vbr_peak", "-b:v", $"{s.Rate.AverageKbps}k", "-maxrate", $"{s.Rate.MaxKbps ?? s.Rate.AverageKbps}k", "-bufsize", $"{buffer}k"]);
                break;
            case EncoderFamily.Qsv:
                a.AddRange(["-preset", s.Preset ?? "slower", "-look_ahead", "1", "-g", gop.ToString(CultureInfo.InvariantCulture),
                    "-bf", s.BFrames.ToString(CultureInfo.InvariantCulture)]);
                if (s.Encoder.Codec == VideoCodec.H264)
                    a.AddRange(["-profile:v", "high"]);
                else if (s.Encoder.Codec == VideoCodec.Hevc)
                    a.AddRange(["-profile:v", "main", "-tag:v", "hvc1"]);
                if (s.Rate.Quality is { } icq)
                    a.AddRange(["-global_quality", F(icq + 2)]);
                else
                    a.AddRange(["-b:v", $"{s.Rate.AverageKbps}k", "-maxrate", $"{s.Rate.MaxKbps ?? s.Rate.AverageKbps}k", "-bufsize", $"{buffer}k"]);
                break;
        }
        return a;
    }

    static void AddQualityOrBitrate(List<string> a, RateControl rate, string qualityFlag, double? quality, int buffer)
    {
        if (quality is { } q)
        {
            a.AddRange([qualityFlag, F(q)]);
            if (rate.MaxKbps is { } max)
                a.AddRange(["-maxrate", $"{max}k", "-bufsize", $"{buffer}k"]);
        }
        else
            a.AddRange(["-b:v", $"{rate.AverageKbps}k", "-maxrate", $"{rate.MaxKbps ?? rate.AverageKbps}k", "-bufsize", $"{buffer}k"]);
    }
}

/// <summary>The lowest H.264 level that holds a picture size and frame rate (ITU-T H.264 Table A-1).</summary>
public static class CodecLevels
{
    // level, MaxMBPS (macroblocks/s), MaxFS (macroblocks/frame)
    static readonly (string Level, long Mbps, long Fs)[] H264Table =
    [
        ("3.0", 40_500, 1_620), ("3.1", 108_000, 3_600), ("3.2", 216_000, 5_120),
        ("4.0", 245_760, 8_192), ("4.1", 245_760, 8_192), ("4.2", 522_240, 8_704),
        ("5.0", 589_824, 22_080), ("5.1", 983_040, 36_864), ("5.2", 2_073_600, 36_864),
        ("6.0", 4_177_920, 139_264), ("6.1", 8_355_840, 139_264), ("6.2", 16_711_680, 139_264),
    ];

    public static string H264(int width, int height, double fps)
    {
        long mbs = (long)Math.Ceiling(width / 16.0) * (long)Math.Ceiling(height / 16.0);
        double rate = mbs * fps;
        foreach (var (level, mbps, fs) in H264Table)
            if (mbs <= fs && rate <= mbps)
                return level;
        return "6.2";
    }
}
