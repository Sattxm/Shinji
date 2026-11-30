// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Probe;

/// <summary>One measured property, or the reason it is not known (spec §32, §68: never invented).</summary>
public sealed record SummaryField(string Name, string? Value, string? NotKnown = null)
{
    public string Shown => Value ?? $"Not measured ({NotKnown})";
}

/// <summary>A file's verified properties, as the Quality Checker shows them side by side.</summary>
public sealed record MediaSummary(string Path, IReadOnlyList<SummaryField> Fields)
{
    public string? this[string name] => Fields.FirstOrDefault(f => f.Name == name)?.Value;

    /// <summary>Reads the file (probe, packet timing, and optionally unique frames by decoding it).</summary>
    public static async Task<MediaSummary> ReadAsync(string path, bool measureUniqueFrames = true, CancellationToken ct = default, FfTools? tools = null)
    {
        var r = await SourceAnalysis.AnalyzeAsync(path, measureUniqueFrames, ct, tools).ConfigureAwait(false);
        return From(r, measureUniqueFrames);
    }

    public static MediaSummary From(SourceReport r, bool uniqueMeasured = true)
    {
        var inv = CultureInfo.InvariantCulture;
        var m = r.Media;
        var f = new List<SummaryField>();
        if (m.Video is { } v)
        {
            f.Add(new("Resolution", $"{v.DisplayWidth}×{v.DisplayHeight}" + (v.Rotation != 0 ? $" (rotated {v.Rotation}°)" : "")));
            f.Add(new("Codec", $"{v.Codec.ToUpperInvariant()}{(v.Profile != null ? " " + v.Profile : "")}{(v.Level is { } l ? " @ " + (l / 10.0).ToString("0.0", inv) : "")}"));
            f.Add(new("Frame rate (container)", $"{v.NominalFps.Display} nominal, {v.AverageFps.Display} average"));
            f.Add(r.Timing is { } t
                ? new("Frame rate (measured)", $"{t.MeasuredFps.ToString("0.###", inv)} fps, {(t.IsConstant ? "constant" : $"variable ({t.IrregularShare:P0} irregular)")}")
                : new("Frame rate (measured)", null, "no video timestamps"));
            f.Add(r.Timing?.UniqueFps is { } u
                ? new("Unique frames", $"{u.ToString("0.##", inv)} per second")
                : new("Unique frames", null, uniqueMeasured ? "could not decode" : "not requested"));
            f.Add(new("Frames", r.Timing?.FrameCount.ToString(inv) ?? v.FrameCount?.ToString(inv)));
            f.Add(new("Pixel format", $"{v.PixelFormat} ({v.BitDepth}-bit)"));
            f.Add(new("Colour", (v.Color.IsHdr ? (v.Color.IsHlg ? "HDR HLG" : "HDR PQ") : "SDR") +
                                $", matrix {v.Color.Matrix ?? "untagged"}, primaries {v.Color.Primaries ?? "untagged"}, transfer {v.Color.Transfer ?? "untagged"}, range {v.Color.Range ?? "untagged"}"));
            f.Add(v.BitRate is { } vb ? new("Video bitrate", $"{vb / 1e6:0.##} Mbit/s") : new("Video bitrate", null, "not stated in the file"));
        }
        else
            f.Add(new("Video", null, "no video stream"));
        f.Add(new("Duration", $"{m.DurationSeconds.ToString("0.###", inv)} s"));
        f.Add(new("File size", $"{m.SizeBytes / 1048576.0:0.##} MB"));
        f.Add(m.BitRate is { } br ? new("Overall bitrate", $"{br / 1e6:0.##} Mbit/s") : new("Overall bitrate", null, "not stated in the file"));
        f.Add(m.Audio.Count == 0
            ? new("Audio", "none")
            : new("Audio", string.Join("; ", m.Audio.Select(a => $"{a.Codec.ToUpperInvariant()}{(a.Profile != null ? " " + a.Profile : "")} {a.SampleRate} Hz {a.Channels} ch" + (a.BitRate is { } ab ? $" {ab / 1000} kbit/s" : "")))));
        f.Add(new("Container", m.FormatName));
        return new MediaSummary(m.Path, f);
    }
}
