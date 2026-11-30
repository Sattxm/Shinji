// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
namespace Shinji.Quality.Probe;

/// <summary>An exact frame rate (60000/1001 stays exact; never rounded before it is needed).</summary>
public readonly record struct Rational(long Num, long Den)
{
    public double Value => Den == 0 ? 0 : (double)Num / Den;
    public bool IsValid => Num > 0 && Den > 0;

    public static Rational Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return default;
        int slash = s.IndexOf('/');
        if (slash < 0)
            return double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out double d) ? FromDouble(d) : default;
        return long.TryParse(s[..slash], out long n) && long.TryParse(s[(slash + 1)..], out long den) ? new Rational(n, den) : default;
    }

    /// <summary>Common NTSC rates become exact fractions (59.94 → 60000/1001); others become n/1 or n/1000.</summary>
    public static Rational FromDouble(double fps)
    {
        foreach (int baseRate in new[] { 24, 30, 48, 60, 90, 120, 144, 240 })
        {
            double ntsc = baseRate * 1000.0 / 1001.0;
            if (Math.Abs(fps - ntsc) < 0.005)
                return new Rational(baseRate * 1000L, 1001);
        }
        if (Math.Abs(fps - Math.Round(fps)) < 0.001)
            return new Rational((long)Math.Round(fps), 1);
        return new Rational((long)Math.Round(fps * 1000), 1000);
    }

    public override string ToString() => Den == 1 ? Num.ToString() : $"{Num}/{Den}";

    /// <summary>For display: "60", "59.94", "29.97".</summary>
    public string Display => Den == 1 ? Num.ToString() : Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>How a stream's colours are described (ffprobe's names). Untagged fields are null, not guessed.</summary>
public sealed record ColorInfo(string? Range, string? Matrix, string? Transfer, string? Primaries)
{
    /// <summary>PQ (HDR10, Dolby Vision base) or HLG.</summary>
    public bool IsHdr => Transfer is "smpte2084" or "arib-std-b67";

    public bool IsHlg => Transfer == "arib-std-b67";

    /// <summary>Full range (0-255), as screen captures and some phones write; TikTok expects limited (TV) range.</summary>
    public bool IsFullRange => Range is "pc" or "jpeg";

    /// <summary>BT.601 matrix (SD video, some captures): converted to BT.709 for TikTok.</summary>
    public bool IsBt601 => Matrix is "smpte170m" or "bt470bg";

    public bool IsBt709Tagged => Matrix == "bt709" && (Transfer is null or "bt709") && (Primaries is null or "bt709") && !IsFullRange;

    public bool IsUntagged => Range is null or "unknown" && Matrix is null or "unknown" && Transfer is null or "unknown" && Primaries is null or "unknown";
}

public sealed record VideoStreamInfo(
    int Index,
    string Codec,
    string? Profile,
    int? Level,
    string? CodecTag,
    int Width,
    int Height,
    int Rotation,
    string? PixelFormat,
    int BitDepth,
    Rational NominalFps,
    Rational AverageFps,
    long? FrameCount,
    double? DurationSeconds,
    long? BitRate,
    ColorInfo Color,
    string? FieldOrder,
    bool HasDolbyVision)
{
    /// <summary>The picture as shown: a phone clip stored landscape with a 90° rotation is shown portrait.</summary>
    public int DisplayWidth => Rotation % 180 == 0 ? Width : Height;
    public int DisplayHeight => Rotation % 180 == 0 ? Height : Width;
    public bool IsPortrait => DisplayHeight > DisplayWidth;
    public bool IsInterlaced => FieldOrder is "tt" or "bb" or "tb" or "bt";
    public bool Is420 => PixelFormat is "yuv420p" or "yuvj420p" or "nv12" or "yuv420p10le" or "p010le";
    public bool Is8Bit420 => PixelFormat is "yuv420p" or "yuvj420p" or "nv12";
}

public sealed record AudioStreamInfo(
    int Index,
    string Codec,
    string? Profile,
    int SampleRate,
    int Channels,
    string? ChannelLayout,
    long? BitRate,
    double? DurationSeconds,
    string? Title,
    string? Language)
{
    public bool IsAacLc => Codec == "aac" && (Profile is null or "LC");
}

/// <summary>Everything Shinji reads from one file before deciding how to prepare it.</summary>
public sealed record MediaInfo(
    string Path,
    string FormatName,
    double DurationSeconds,
    long SizeBytes,
    long? BitRate,
    VideoStreamInfo? Video,
    IReadOnlyList<AudioStreamInfo> Audio,
    IReadOnlyDictionary<string, string> Tags)
{
    public bool HasVideo => Video != null;
    public AudioStreamInfo? FirstAudio => Audio.Count > 0 ? Audio[0] : null;

    /// <summary>MP4/MOV family (ffprobe names the demuxer "mov,mp4,m4a,3gp,3g2,mj2").</summary>
    public bool IsMp4Family => FormatName.Contains("mp4", StringComparison.Ordinal) || FormatName.Contains("mov", StringComparison.Ordinal);
    public bool IsMatroska => FormatName.Contains("matroska", StringComparison.Ordinal) || FormatName.Contains("webm", StringComparison.Ordinal);

    /// <summary>Video bitrate when the stream says it, else the file's overall bitrate (MKV streams often carry none).</summary>
    public long? VideoBitRateOrOverall => Video?.BitRate ?? BitRate;
}
