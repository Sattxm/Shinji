// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Encoding;

public enum VideoCodec { H264, Hevc, Av1 }

public enum EncoderFamily { X264, X265, SvtAv1, Nvenc, Amf, Qsv }

/// <summary>One FFmpeg video encoder Shinji knows how to drive.</summary>
public sealed record EncoderInfo(string Name, VideoCodec Codec, EncoderFamily Family, bool IsHardware, string DisplayName);

/// <summary>An encoder and whether it actually started on this PC (built into FFmpeg is not enough for hardware).</summary>
public sealed record EncoderStatus(EncoderInfo Encoder, bool BuiltIn, bool Works, string? Failure);

/// <summary>
/// The encoders this FFmpeg has and that really start here: a hardware encoder is tried with a few frames, so a missing
/// driver or an unsupported card is found before an export (spec §39: only expose available encoders).
/// </summary>
public static class EncoderCatalog
{
    public static readonly IReadOnlyList<EncoderInfo> Known =
    [
        new("libx264", VideoCodec.H264, EncoderFamily.X264, false, "x264 (CPU)"),
        new("h264_nvenc", VideoCodec.H264, EncoderFamily.Nvenc, true, "NVIDIA NVENC H.264"),
        new("h264_amf", VideoCodec.H264, EncoderFamily.Amf, true, "AMD AMF H.264"),
        new("h264_qsv", VideoCodec.H264, EncoderFamily.Qsv, true, "Intel Quick Sync H.264"),
        new("libx265", VideoCodec.Hevc, EncoderFamily.X265, false, "x265 (CPU)"),
        new("hevc_nvenc", VideoCodec.Hevc, EncoderFamily.Nvenc, true, "NVIDIA NVENC HEVC"),
        new("hevc_amf", VideoCodec.Hevc, EncoderFamily.Amf, true, "AMD AMF HEVC"),
        new("hevc_qsv", VideoCodec.Hevc, EncoderFamily.Qsv, true, "Intel Quick Sync HEVC"),
        new("libsvtav1", VideoCodec.Av1, EncoderFamily.SvtAv1, false, "SVT-AV1 (CPU)"),
        new("av1_nvenc", VideoCodec.Av1, EncoderFamily.Nvenc, true, "NVIDIA NVENC AV1"),
        new("av1_amf", VideoCodec.Av1, EncoderFamily.Amf, true, "AMD AMF AV1"),
        new("av1_qsv", VideoCodec.Av1, EncoderFamily.Qsv, true, "Intel Quick Sync AV1"),
    ];

    public static EncoderInfo? ByName(string name) => Known.FirstOrDefault(e => e.Name == name);

    /// <summary>The encoder names this FFmpeg was built with (ffmpeg -encoders).</summary>
    public static async Task<HashSet<string>> BuiltInAsync(FfTools tools, CancellationToken ct = default)
    {
        var result = await ToolRunner.RunAsync(tools.FFmpeg, ["-hide_banner", "-encoders"], ct).ConfigureAwait(false);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string raw in result.StdOut.Split('\n'))
        {
            // " V....D libx264              libx264 H.264 / AVC ..."
            string line = raw.Trim();
            var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[0].Length == 6 && parts[0][0] is 'V' or 'A' or 'S')
                names.Add(parts[1]);
        }
        return names;
    }

    /// <summary>Every known encoder: built in, and (hardware ones) tried with a few frames at a TikTok-like size.</summary>
    public static async Task<IReadOnlyList<EncoderStatus>> DetectAsync(FfTools? tools = null, CancellationToken ct = default)
    {
        tools ??= FfTools.Require();
        var builtIn = await BuiltInAsync(tools, ct).ConfigureAwait(false);
        var tasks = Known.Select(async e =>
        {
            if (!builtIn.Contains(e.Name))
                return new EncoderStatus(e, false, false, "not in this FFmpeg build");
            if (!e.IsHardware)
                return new EncoderStatus(e, true, true, null);
            string? failure = await TryEncodeAsync(tools, e, ct).ConfigureAwait(false);
            return new EncoderStatus(e, true, failure == null, failure);
        });
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>Null when the encoder took a few 1080×1920 frames; else the reason it did not (driver, card, session limit).</summary>
    static async Task<string?> TryEncodeAsync(FfTools tools, EncoderInfo e, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var r = await ToolRunner.RunAsync(tools.FFmpeg,
                ["-hide_banner", "-v", "error", "-f", "lavfi", "-i", "testsrc2=size=1080x1920:rate=60", "-frames:v", "5",
                 "-pix_fmt", e.Family == EncoderFamily.Qsv ? "nv12" : "yuv420p", "-c:v", e.Name, "-f", "null", "-"], timeout.Token).ConfigureAwait(false);
            if (r.Ok)
                return null;
            string last = r.StdErrTail.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? $"exit code {r.ExitCode}";
            return last.Length > 200 ? last[..200] : last;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return "did not answer within 20 seconds";
        }
    }

    /// <summary>
    /// The encoder to use for a codec: the preferred one when it works, else the best working hardware encoder when
    /// hardware is preferred, else the CPU encoder. Null when nothing for that codec works (with the reason).
    /// </summary>
    public static EncoderInfo? Choose(IReadOnlyList<EncoderStatus> detected, VideoCodec codec, string? preferred, bool preferHardware, out string? note)
    {
        note = null;
        var working = detected.Where(s => s.Works && s.Encoder.Codec == codec).Select(s => s.Encoder).ToList();
        if (preferred != null)
        {
            if (working.FirstOrDefault(e => e.Name == preferred) is { } p)
                return p;
            note = $"{ByName(preferred)?.DisplayName ?? preferred} is not available on this PC; another encoder was used.";
        }
        if (preferHardware && working.FirstOrDefault(e => e.IsHardware) is { } hw)
            return hw;
        return working.FirstOrDefault(e => !e.IsHardware) ?? working.FirstOrDefault();
    }
}
