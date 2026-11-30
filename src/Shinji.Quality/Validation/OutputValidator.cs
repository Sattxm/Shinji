// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Validation;

public enum CheckOutcome { Pass, Warn, Fail }

/// <summary>One verified property of an output (spec §68: verified values only; unmeasured is never shown as passed).</summary>
public sealed record ValidationCheck(string Id, CheckOutcome Outcome, string Detail);

public sealed record ValidationReport(string Path, IReadOnlyList<ValidationCheck> Checks, MediaInfo? Media)
{
    public bool Passed => Checks.All(c => c.Outcome != CheckOutcome.Fail);
    public IEnumerable<ValidationCheck> Failures => Checks.Where(c => c.Outcome == CheckOutcome.Fail);
}

/// <summary>Packet and decoded-picture hashes (the Open Quality Method's technique, MIT): proof that a copy is a copy.</summary>
public static class StreamHashes
{
    /// <summary>SHA-256 over the compressed packets of one stream ("v:0", "a:0"), without decoding.</summary>
    public static async Task<string?> PacketSha256Async(FfTools tools, IReadOnlyList<string> inputArgs, string stream, CancellationToken ct = default)
    {
        var args = new List<string> { "-hide_banner", "-v", "error" };
        args.AddRange(inputArgs);
        args.AddRange(["-map", $"0:{stream}", "-c", "copy", "-f", "hash", "-hash", "sha256", "-"]);
        var r = await ToolRunner.RunAsync(tools.FFmpeg, args, ct).ConfigureAwait(false);
        return r.Ok ? ParseHash(r.StdOut) : null;
    }

    /// <summary>SHA-256 over the decoded pictures of one stream (identical pictures, whatever the container).</summary>
    public static async Task<string?> DecodedSha256Async(FfTools tools, string path, string stream = "v:0", CancellationToken ct = default)
    {
        var r = await ToolRunner.RunAsync(tools.FFmpeg,
            ["-hide_banner", "-v", "error", "-i", path, "-map", $"0:{stream}", "-f", "hash", "-hash", "sha256", "-"], ct).ConfigureAwait(false);
        return r.Ok ? ParseHash(r.StdOut) : null;
    }

    static string? ParseHash(string stdout)
    {
        string line = stdout.Trim();
        int eq = line.IndexOf('=');
        return eq > 0 ? line[(eq + 1)..].Trim() : null;
    }
}

/// <summary>Checks a written output against what its plan promised, before it is allowed to replace anything.</summary>
public static class OutputValidator
{
    public static async Task<ValidationReport> ValidateAsync(OutputExpectation exp, FfTools tools, CancellationToken ct = default)
    {
        var checks = new List<ValidationCheck>();
        string path = exp.WritePath;
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            return new ValidationReport(path, [new("exists", CheckOutcome.Fail, "No output file was written.")], null);

        // Structure: the box layout and fast start.
        try
        {
            var boxes = Mp4Boxes.TopLevel(path);
            checks.Add(new("structure", CheckOutcome.Pass, "MP4 boxes: " + string.Join(", ", boxes.Select(b => b.Type))));
            checks.Add(Mp4Boxes.IsFastStart(boxes)
                ? new("faststart", CheckOutcome.Pass, "The index (moov) is before the media (mdat).")
                : new("faststart", CheckOutcome.Fail, "The index is not at the front of the file."));
        }
        catch (InvalidDataException e)
        {
            checks.Add(new("structure", CheckOutcome.Fail, "The MP4 structure is invalid: " + e.Message));
            return new ValidationReport(path, checks, null);
        }

        MediaInfo media;
        try
        {
            media = await MediaProbe.ProbeAsync(path, ct, tools).ConfigureAwait(false);
        }
        catch (SqeException e)
        {
            checks.Add(new("probe", CheckOutcome.Fail, e.Message));
            return new ValidationReport(path, checks, null);
        }
        var v = media.Video;
        if (v == null)
        {
            checks.Add(new("video", CheckOutcome.Fail, "The output has no video stream."));
            return new ValidationReport(path, checks, media);
        }

        if (exp.VideoCodec != null)
            checks.Add(v.Codec == exp.VideoCodec
                ? new("codec", CheckOutcome.Pass, $"Video codec {v.Codec}.")
                : new("codec", CheckOutcome.Fail, $"Video codec is {v.Codec}, expected {exp.VideoCodec}."));
        if (exp.RequireH264High)
            checks.Add(v.Profile is "High" or "Main" or "Constrained Baseline"
                ? new("h264-profile", v.Profile == "High" ? CheckOutcome.Pass : CheckOutcome.Warn, $"H.264 profile {v.Profile}, level {(v.Level is { } l ? (l / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "?")}.")
                : new("h264-profile", CheckOutcome.Fail, $"H.264 profile is {v.Profile ?? "unknown"}."));
        if (exp.Width > 0)
            checks.Add(v.Width == exp.Width && v.Height == exp.Height
                ? new("size", CheckOutcome.Pass, $"{v.Width}×{v.Height}.")
                : new("size", CheckOutcome.Fail, $"Size is {v.Width}×{v.Height}, expected {exp.Width}×{exp.Height}."));
        checks.Add(v.Is8Bit420
            ? new("pixfmt", CheckOutcome.Pass, $"Pixel format {v.PixelFormat}.")
            : new("pixfmt", exp.SourcePacketInput != null ? CheckOutcome.Warn : CheckOutcome.Fail, $"Pixel format is {v.PixelFormat}, TikTok expects yuv420p."));

        if (exp.RequireBt709)
        {
            var c = v.Color;
            checks.Add(c.Matrix == "bt709" && c.Primaries == "bt709" && c.Transfer == "bt709" && c.Range == "tv"
                ? new("bt709", CheckOutcome.Pass, "Tagged BT.709, limited range.")
                : new("bt709", CheckOutcome.Fail, $"Colour tags are matrix={c.Matrix ?? "none"} primaries={c.Primaries ?? "none"} transfer={c.Transfer ?? "none"} range={c.Range ?? "none"}."));
        }

        var timing = await SourceAnalysis.MeasureTimingAsync(path, ct, tools).ConfigureAwait(false);
        if (exp.Fps is { } fps)
        {
            double measured = timing?.MeasuredFps ?? 0;
            checks.Add(Math.Abs(measured - fps.Value) <= Math.Max(0.05, fps.Value * 0.01)
                ? new("fps", CheckOutcome.Pass, $"{measured:0.###} fps measured from timestamps (expected {fps.Display}).")
                : new("fps", CheckOutcome.Fail, $"{measured:0.###} fps measured, expected {fps.Display}."));
        }
        if (exp.RequireCfr)
            checks.Add(timing is { IsConstant: true }
                ? new("cfr", CheckOutcome.Pass, "Constant frame timing.")
                : new("cfr", CheckOutcome.Fail, $"Frame timing is uneven ({timing?.IrregularShare:P1} irregular)."));

        // Audio.
        var a = media.FirstAudio;
        if (exp.ExpectAudio)
        {
            if (a == null)
                checks.Add(new("audio", CheckOutcome.Fail, "The output has no audio, the source had."));
            else if (exp.RequireAac48k)
                checks.Add(a.IsAacLc && a.SampleRate == 48000
                    ? new("audio", CheckOutcome.Pass, $"AAC-LC {a.SampleRate} Hz, {a.Channels} channel(s).")
                    : new("audio", CheckOutcome.Fail, $"Audio is {a.Codec} {a.Profile} {a.SampleRate} Hz, expected AAC-LC 48 kHz."));
            else
                checks.Add(a.IsAacLc
                    ? new("audio", CheckOutcome.Pass, $"AAC-LC {a.SampleRate} Hz, {a.Channels} channel(s).")
                    : new("audio", CheckOutcome.Fail, $"Audio is {a.Codec}, expected AAC."));
            if (media.Audio.Count > 1)
                checks.Add(new("audio-tracks", CheckOutcome.Fail, $"{media.Audio.Count} audio tracks; TikTok expects one."));
        }

        // Duration.
        double dur = v.DurationSeconds ?? media.DurationSeconds;
        if (exp.ExpectedDurationSeconds > 0)
            checks.Add(Math.Abs(dur - exp.ExpectedDurationSeconds) <= exp.DurationTolerance
                ? new("duration", CheckOutcome.Pass, $"{dur:0.###} s (expected {exp.ExpectedDurationSeconds:0.###} s).")
                : new("duration", CheckOutcome.Fail, $"{dur:0.###} s, expected {exp.ExpectedDurationSeconds:0.###} s ±{exp.DurationTolerance:0.###}."));

        // Full decode: every frame of the streams viewers see and hear.
        var decode = await ToolRunner.RunAsync(tools.FFmpeg, ["-hide_banner", "-v", "error", "-i", path, "-map", "0:v:0", "-map", "0:a?", "-f", "null", "-"], ct,
            priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        int errorLines = decode.StdErrTail.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
        checks.Add(decode.Ok && errorLines == 0
            ? new("decode", CheckOutcome.Pass, "Decodes completely without errors.")
            : new("decode", CheckOutcome.Fail, $"Decoding reported problems: {Truncate(decode.StdErrTail, 300)}"));

        // Turbo: the video packets must be the source's, byte for byte.
        if (exp.SourcePacketInput is { } srcInput)
        {
            string? srcHash = await StreamHashes.PacketSha256Async(tools, srcInput, "v:0", ct).ConfigureAwait(false);
            string? outHash = await StreamHashes.PacketSha256Async(tools, ["-i", path], "v:0", ct).ConfigureAwait(false);
            checks.Add(srcHash != null && srcHash == outHash
                ? new("video-packets-identical", CheckOutcome.Pass, $"Video packets identical to the source (SHA-256 {srcHash![..16]}…).")
                : new("video-packets-identical", CheckOutcome.Fail, "The video packets differ from the source; the video was not preserved."));
        }
        return new ValidationReport(path, checks, media);
    }

    static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
