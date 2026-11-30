// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shinji.Quality.Encoding;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Metrics;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Bench;

/// <summary>One export variant to compare (a method, optionally with a framing).</summary>
public sealed record BenchCandidate(string Name, string MethodId, Composition? Composition = null);

/// <summary>Everything measured about one candidate (spec §69). Null metrics were not measured, with the reason.</summary>
public sealed record BenchResult
{
    public required string Id { get; init; }
    public required DateTime Date { get; init; }
    public required string Source { get; init; }
    public required string SourceSummary { get; init; }
    public required string Candidate { get; init; }
    public required string MethodId { get; init; }
    public string? MethodVersion { get; init; }
    public string? Encoder { get; init; }
    public required bool Succeeded { get; init; }
    public string? Error { get; init; }
    public string? OutputPath { get; init; }
    public double ProcessingSeconds { get; init; }
    public long? Bytes { get; init; }
    public double? BitrateMbps { get; init; }
    public string? Resolution { get; init; }
    public double? MeasuredFps { get; init; }
    public bool? ConstantTiming { get; init; }
    public long? Frames { get; init; }
    public bool? DecodesClean { get; init; }
    public bool? ValidationPassed { get; init; }
    public double? Psnr { get; init; }
    public double? Ssim { get; init; }
    public double? Vmaf { get; init; }
    public string? VmafUnavailable { get; init; }
    public double? UniqueFps { get; init; }
    /// <summary>What the metrics compare against (the source framed like the candidate, encoded losslessly).</summary>
    public string? Reference { get; init; }
}

/// <summary>
/// The local benchmark database: one JSON object per line (benchmarks.jsonl), appended, never rewritten, so a crash can at
/// worst lose the line being written. Readable by any tool; no native database engine to ship.
/// </summary>
public sealed class BenchmarkStore(string path)
{
    public string Path { get; } = path;

    static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public void Append(BenchResult result)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        File.AppendAllText(Path, JsonSerializer.Serialize(result, Json) + "\n");
    }

    /// <summary>Every readable record (a damaged line is skipped and counted, never fatal).</summary>
    public IReadOnlyList<BenchResult> ReadAll(out int damaged)
    {
        damaged = 0;
        var list = new List<BenchResult>();
        if (!File.Exists(Path))
            return list;
        foreach (string line in File.ReadLines(Path))
        {
            if (line.Trim().Length == 0)
                continue;
            try
            {
                if (JsonSerializer.Deserialize<BenchResult>(line, Json) is { } r)
                    list.Add(r);
            }
            catch (JsonException)
            {
                damaged++;
            }
        }
        return list;
    }
}

/// <summary>
/// Makes controlled candidates from one source and measures each against it (spec §69). The matrix is small and explicit
/// (never every combination): by default the stable methods plus the lab arms that matter for TikTok retention tests.
/// </summary>
public static class BenchmarkRunner
{
    /// <summary>The default comparison set, all at the same 9:16 frame so the pictures are comparable.</summary>
    public static IReadOnlyList<BenchCandidate> DefaultCandidates(bool includeLab) =>
    [
        new("Safe 60", "safe60", Composition.Vertical1080()),
        new("Studio", "studio", Composition.Vertical1080()),
        .. includeLab
            ? new BenchCandidate[]
            {
                new("Lab: HEVC 1080p60", "lab.hevc-1080p60", Composition.Vertical1080()),
                new("Lab: 1440p60", "lab.1440p60", Composition.Vertical1440()),
                new("Lab: CBR 50 Mbps", "lab.cbr-50m", Composition.Vertical1080()),
            }
            : [],
    ];

    /// <param name="outDir">Where the candidate files are written (one per candidate).</param>
    public static async Task<IReadOnlyList<BenchResult>> RunAsync(string source, string outDir, IReadOnlyList<BenchCandidate> candidates,
        BenchmarkStore? store, FfTools tools, IReadOnlyList<EncoderStatus> encoders, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(outDir);
        var srcSummary = await MediaSummary.ReadAsync(source, measureUniqueFrames: false, ct, tools).ConfigureAwait(false);
        string summary = $"{srcSummary["Resolution"]}, {srcSummary["Frame rate (measured)"]}, {srcSummary["Codec"]}";
        var runner = new JobRunner(tools, encoders);
        var results = new List<BenchResult>();
        var references = new Dictionary<string, string>();
        foreach (var c in candidates)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Exporting {c.Name}");
            string file = Path.Combine(outDir, $"{Path.GetFileNameWithoutExtension(source)} - {Safe(c.Name)}.mp4");
            var sw = Stopwatch.StartNew();
            var job = await runner.RunAsync(RenderJob.Create(new ExportRequest { SourcePath = source, OutputPath = file, MethodId = c.MethodId, Composition = c.Composition }),
                null, ct).ConfigureAwait(false);
            sw.Stop();
            var method = MethodCatalog.BuiltIn.Find(job.ResolvedMethod ?? c.MethodId);
            BenchResult result;
            if (job.State != JobState.Completed)
            {
                result = new BenchResult
                {
                    Id = Guid.NewGuid().ToString("N")[..12], Date = DateTime.UtcNow, Source = source, SourceSummary = summary, Candidate = c.Name,
                    MethodId = c.MethodId, MethodVersion = method?.Version, Succeeded = false, Error = job.Error, ProcessingSeconds = sw.Elapsed.TotalSeconds,
                };
            }
            else
            {
                var output = job.Outputs.First(o => o.Role == "delivery");
                var media = output.Validation.Media!;
                progress?.Report($"Measuring {c.Name}");
                // Fidelity is measured against the source framed exactly like the candidate (lossless): a cropped 9:16
                // candidate compared with the uncropped landscape source would measure the crop, not the encode.
                string key = c.Composition is { } cc ? $"{cc.Width}x{cc.Height}-{cc.Mode}-{cc.FocusX}" : "source";
                if (!references.TryGetValue(key, out string? reference))
                    references[key] = reference = c.Composition == null ? source : await MakeReferenceAsync(source, c.Composition, outDir, key, tools, ct).ConfigureAwait(false);
                var cmp = await QualityMetrics.CompareAsync(reference, output.Path, measureUniqueFps: true, ct, tools).ConfigureAwait(false);
                var timing = await SourceAnalysis.MeasureTimingAsync(output.Path, ct, tools).ConfigureAwait(false);
                result = new BenchResult
                {
                    Id = Guid.NewGuid().ToString("N")[..12], Date = DateTime.UtcNow, Source = source, SourceSummary = summary, Candidate = c.Name,
                    MethodId = job.ResolvedMethod ?? c.MethodId, MethodVersion = method?.Version,
                    Encoder = job.Explanation.FirstOrDefault(l => l.StartsWith("Encoder:", StringComparison.Ordinal)),
                    Succeeded = true, OutputPath = output.Path, ProcessingSeconds = sw.Elapsed.TotalSeconds, Bytes = output.Bytes,
                    BitrateMbps = media.DurationSeconds > 0 ? output.Bytes * 8 / media.DurationSeconds / 1e6 : null,
                    Resolution = media.Video is { } v ? $"{v.Width}×{v.Height}" : null,
                    MeasuredFps = timing?.MeasuredFps, ConstantTiming = timing?.IsConstant, Frames = timing?.FrameCount,
                    DecodesClean = output.Validation.Checks.Any(k => k.Id == "decode" && k.Outcome == Validation.CheckOutcome.Pass),
                    ValidationPassed = output.Validation.Passed,
                    Psnr = cmp.Psnr.Value, Ssim = cmp.Ssim.Value, Vmaf = cmp.Vmaf.Value, VmafUnavailable = cmp.Vmaf.Unavailable,
                    UniqueFps = cmp.CandidateUniqueFps.Value,
                    Reference = c.Composition == null ? "the source" : $"the source framed {c.Composition.Width}×{c.Composition.Height} ({c.Composition.Mode}), lossless",
                };
            }
            store?.Append(result);
            results.Add(result);
        }
        return results;
    }

    /// <summary>The source with the candidate's colour normalisation and framing, encoded losslessly (x264 QP 0).</summary>
    static async Task<string> MakeReferenceAsync(string source, Composition comp, string outDir, string key, FfTools tools, CancellationToken ct)
    {
        var report = await SourceAnalysis.AnalyzeAsync(source, measureUniqueFrames: false, ct, tools).ConfigureAwait(false);
        var v = report.Media.Video ?? throw new SqeException(SqeError.UnsupportedInput, "The source has no video.");
        var chain = new List<string>(FilterGraph.ColorToBt709(v, out _)) { FilterGraph.Compose(comp, v, comp.Width, comp.Height, out _, out _), "format=yuv420p" };
        string path = Path.Combine(outDir, $".reference-{Safe(key)}.mkv");
        var r = await ToolRunner.RunAsync(tools.FFmpeg, ["-hide_banner", "-v", "error", "-y", "-i", source, "-map", "0:v:0", "-filter_complex", string.Join(',', chain),
            "-fps_mode", "cfr", "-r", Planner.SourceRate(report).ToString(), "-c:v", "libx264", "-qp", "0", "-preset", "ultrafast", path], ct).ConfigureAwait(false);
        if (!r.Ok)
            throw new SqeException(SqeError.ToolFailed, "The lossless reference could not be made: " + r.StdErrTail.Split('\n').LastOrDefault());
        return path;
    }

    static string Safe(string name) => string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ':' ? '-' : ch));
}
