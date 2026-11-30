// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using System.Text.RegularExpressions;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Metrics;

/// <summary>A measured value, or the honest reason it was not measured (spec §32: unavailable is shown as unavailable).</summary>
public sealed record Measurement(double? Value, string? Unavailable = null)
{
    public static Measurement Of(double v) => new(v);
    public static Measurement No(string why) => new(null, why);
    public override string ToString() => Value is { } v ? v.ToString("0.####", CultureInfo.InvariantCulture) : $"not measured ({Unavailable})";
}

/// <summary>How a candidate compares with its reference, after aligning size and frame rate.</summary>
public sealed record ComparisonResult(string Reference, string Candidate, Measurement Psnr, Measurement Ssim, Measurement Vmaf,
    Measurement ReferenceUniqueFps, Measurement CandidateUniqueFps, string Alignment);

/// <summary>
/// Objective comparisons (spec §69): PSNR, SSIM and, when this FFmpeg has libvmaf, VMAF. The candidate is scaled to the
/// reference's size (bicubic) and both are brought to the lower frame rate first, as the Open Quality Method measures.
/// These numbers judge fidelity to the reference; they cannot judge creative grading or invented AI detail.
/// </summary>
public static partial class QualityMetrics
{
    public static async Task<bool> HasFilterAsync(FfTools tools, string name, CancellationToken ct = default)
    {
        var r = await ToolRunner.RunAsync(tools.FFmpeg, ["-hide_banner", "-filters"], ct).ConfigureAwait(false);
        return r.StdOut.Split('\n').Any(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: >= 2 } p && p[1] == name);
    }

    public static async Task<ComparisonResult> CompareAsync(string reference, string candidate, bool measureUniqueFps = true,
        CancellationToken ct = default, FfTools? tools = null)
    {
        tools ??= FfTools.Require();
        var refInfo = await MediaProbe.ProbeAsync(reference, ct, tools).ConfigureAwait(false);
        var candInfo = await MediaProbe.ProbeAsync(candidate, ct, tools).ConfigureAwait(false);
        if (refInfo.Video is not { } rv || candInfo.Video is not { } cv)
            throw new SqeException(SqeError.UnsupportedInput, "Both files need a video stream to be compared.");
        double fps = Math.Min(rv.AverageFps.Value, cv.AverageFps.Value);
        var rate = Rational.FromDouble(fps);
        int w = rv.DisplayWidth, h = rv.DisplayHeight;
        string align = $"both at {rate.Display} fps; candidate {cv.DisplayWidth}×{cv.DisplayHeight} scaled to {w}×{h} (bicubic)";
        string pre = $"[0:v]fps={rate},scale={w}:{h}:flags=bicubic,format=yuv420p,setpts=PTS-STARTPTS[c];[1:v]fps={rate},format=yuv420p,setpts=PTS-STARTPTS[r]";

        var psnr = await RunMetricAsync(tools, candidate, reference, pre + ";[c][r]psnr", PsnrRegex(), ct).ConfigureAwait(false);
        var ssim = await RunMetricAsync(tools, candidate, reference, pre + ";[c][r]ssim", SsimRegex(), ct).ConfigureAwait(false);
        Measurement vmaf = await HasFilterAsync(tools, "libvmaf", ct).ConfigureAwait(false)
            ? await RunMetricAsync(tools, candidate, reference, pre + $";[c][r]libvmaf=n_threads={Math.Max(1, Environment.ProcessorCount / 2)}", VmafRegex(), ct).ConfigureAwait(false)
            : Measurement.No("this FFmpeg was built without libvmaf");

        Measurement refU = Measurement.No("not requested"), candU = Measurement.No("not requested");
        if (measureUniqueFps)
        {
            refU = await SourceAnalysis.MeasureUniqueFpsAsync(reference, refInfo.DurationSeconds, ct, tools).ConfigureAwait(false) is { } ru ? Measurement.Of(ru) : Measurement.No("could not decode");
            candU = await SourceAnalysis.MeasureUniqueFpsAsync(candidate, candInfo.DurationSeconds, ct, tools).ConfigureAwait(false) is { } cu ? Measurement.Of(cu) : Measurement.No("could not decode");
        }
        return new ComparisonResult(reference, candidate, psnr, ssim, vmaf, refU, candU, align);
    }

    static async Task<Measurement> RunMetricAsync(FfTools tools, string candidate, string reference, string graph, Regex parse, CancellationToken ct)
    {
        var r = await ToolRunner.RunAsync(tools.FFmpeg,
            ["-hide_banner", "-nostats", "-v", "info", "-i", candidate, "-i", reference, "-filter_complex", graph, "-f", "null", "-"], ct,
            priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        if (!r.Ok)
            return Measurement.No("the comparison failed: " + (r.StdErrTail.Split('\n').LastOrDefault() ?? ""));
        var m = parse.Match(r.StdErrTail);
        if (!m.Success)
            return Measurement.No("no result in FFmpeg's output");
        string v = m.Groups[1].Value;
        if (v == "inf")
            return Measurement.Of(double.PositiveInfinity); // identical pictures
        return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? Measurement.Of(d) : Measurement.No("unreadable result");
    }

    [GeneratedRegex(@"PSNR .*average:([0-9.]+|inf)")]
    private static partial Regex PsnrRegex();

    [GeneratedRegex(@"SSIM .*All:([0-9.]+)")]
    private static partial Regex SsimRegex();

    [GeneratedRegex(@"VMAF score: ([0-9.]+)")]
    private static partial Regex VmafRegex();
}
