// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Diagnostics;
using Shinji.Quality.Encoding;
using Shinji.Quality.Methods;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;
using Shinji.Quality.Validation;

namespace Shinji.Quality.Jobs;

/// <summary>
/// Runs one job end to end: analyse the source, plan, write to temporary files beside the outputs, validate every output,
/// and only then move them into place (never over an existing file). On failure or cancellation the temporary files are
/// removed and the source is untouched: the engine never opens a source for writing.
/// </summary>
public sealed class JobRunner(FfTools tools, IReadOnlyList<EncoderStatus> encoders)
{
    public const string TempMarker = ".shinji-partial-";

    /// <summary>Lower process priority for renders (Gaming Priority: recording first).</summary>
    public ProcessPriorityClass RenderPriority { get; init; } = ProcessPriorityClass.BelowNormal;

    public async Task<RenderJob> RunAsync(RenderJob job, IProgress<JobProgress>? progress = null, CancellationToken ct = default)
    {
        var req = job.Request;
        var started = DateTime.UtcNow;
        var sw = Stopwatch.StartNew();
        var temps = new List<string>();
        var notes = new List<string>();
        string? workDir = null;
        job = job with { State = JobState.Preparing, StartedAt = started, Error = null, ErrorKind = null };
        progress?.Report(JobProgress.Start(JobState.Preparing, "Analysing the source"));
        try
        {
            if (!File.Exists(req.SourcePath))
                throw new SqeException(SqeError.MissingInput, $"The source file is not there any more: {req.SourcePath}");
            var catalog = MethodCatalog.WithOverride(req.MethodsOverridePath, out string? catalogProblem);
            var source = await SourceAnalysis.AnalyzeAsync(req.SourcePath, measureUniqueFrames: false, ct, tools).ConfigureAwait(false);

            // AI steps first, in the order of spec §65 (upscale, then interpolate), each its own process writing a lossless
            // intermediate; the export then encodes once from the last one.
            if (req.Upscale is { } upscale)
            {
                var esr = Ai.RealEsrganRuntime.Find() ?? throw new SqeException(SqeError.ToolMissing,
                    "AI upscaling needs the Real-ESRGAN runtime (ai\\realesrgan beside Shinji), which is not installed. Nothing was changed.");
                if (catalog.Get(req.MethodId).Kind == MethodKind.Remux)
                    throw new SqeException(SqeError.InvalidRequest, "Turbo keeps the original video, so it cannot upscale it; choose Auto, Safe 60, Studio or Maximum Quality.");
                var mp = catalog.Get(catalog.Get(req.MethodId).Kind == MethodKind.Auto ? "safe60" : req.MethodId).Params;
                int targetShort = req.Composition is { } tc ? Math.Min(tc.Width, tc.Height) : Math.Min(mp.Width, mp.Height);
                workDir ??= Path.Combine(Path.GetDirectoryName(Path.GetFullPath(req.OutputPath))!, ".shinji-work-" + job.Id);
                string upDir = Path.Combine(workDir, "upscale");
                Directory.CreateDirectory(upDir);
                string upscaled = Path.Combine(workDir, "upscaled.mkv");
                job = job with { State = JobState.Processing };
                var up = await Ai.RealEsrganWorker.UpscaleAsync(tools, esr, req.SourcePath, source.Media.Video!, req.Trim, req.AudioTrack,
                    source.Media.Audio.Count > 0, Planner.SourceRate(source), upscale with { TargetShortSide = targetShort }, upDir, upscaled,
                    (f, stage) => progress?.Report(new JobProgress(JobState.Processing, stage, f * 0.5, 0, null, 0, 0, sw.Elapsed, null)), ct).ConfigureAwait(false);
                notes.Add($"AI upscaling: Real-ESRGAN {up.Choice.Description}: {source.Media.Video!.DisplayWidth}×{source.Media.Video.DisplayHeight} → {up.Width}×{up.Height}, {up.Frames} frames" +
                          (up.TileRetries > 0 ? $" (retried {up.TileRetries}× with smaller tiles after running out of graphics memory)" : "") +
                          (Math.Min(up.Width, up.Height) > targetShort ? $"; the export downsamples it to the {targetShort}-pixel frame with a high-quality filter (AI supersampling)." : "."));
                Directory.Delete(upDir, recursive: true); // frames done; keep only the intermediate
                source = await SourceAnalysis.AnalyzeAsync(upscaled, measureUniqueFrames: false, ct, tools).ConfigureAwait(false);
                req = req with { SourcePath = upscaled, Trim = null, Upscale = null, AudioTrack = 0, MethodId = catalog.Get(req.MethodId).Kind == MethodKind.Auto ? "safe60" : req.MethodId };
            }
            if (req.InterpolateTo is { } interpolateTo)
            {
                var runtime = Ai.RifeRuntime.Find() ?? throw new SqeException(SqeError.ToolMissing,
                    "AI frame interpolation needs the RIFE runtime (ai\\rife beside Shinji), which is not installed. Nothing was changed.");
                var asked = catalog.Get(req.MethodId);
                if (asked.Kind == MethodKind.Remux)
                    throw new SqeException(SqeError.InvalidRequest, "Turbo keeps the original video, so it cannot add interpolated frames; choose Auto, Safe 60 or Studio.");
                string methodAfter = asked.Kind == MethodKind.Auto ? asked.Fallback ?? "safe60" : asked.Id;
                if (interpolateTo.Value > catalog.Get(methodAfter).Params.FpsCap + 0.01)
                    throw new SqeException(SqeError.InvalidRequest, $"{catalog.Get(methodAfter).Name} delivers at most {catalog.Get(methodAfter).Params.FpsCap:0} fps; interpolating to {interpolateTo.Display} would be thrown away.");
                var srcRate = Planner.SourceRate(source);
                workDir ??= Path.Combine(Path.GetDirectoryName(Path.GetFullPath(req.OutputPath))!, ".shinji-work-" + job.Id);
                string rifeDir = Path.Combine(workDir, "rife");
                Directory.CreateDirectory(rifeDir);
                string intermediate = Path.Combine(workDir, "interpolated.mkv");
                job = job with { State = JobState.Processing };
                var interp = await Ai.RifeWorker.InterpolateAsync(tools, runtime, req.SourcePath, source.Media.Video!, req.Trim, req.AudioTrack,
                    source.Media.Audio.Count > 0, srcRate, interpolateTo, rifeDir, intermediate,
                    (f, stage) => progress?.Report(new JobProgress(JobState.Processing, stage, f * 0.5, 0, null, 0, 0, sw.Elapsed, null)), ct).ConfigureAwait(false);
                notes.Add($"AI interpolation: RIFE {Ai.RifeRuntime.DefaultModel.Replace("rife-", "")}, {srcRate.Display} → {interpolateTo.Display} fps; " +
                          $"{interp.SourceFrames} real frames became {interp.OutputFrames}; {interp.CutFramesKept} in-between frame(s) at scene cuts were kept as real frames (no morphing between shots).");
                source = await SourceAnalysis.AnalyzeAsync(intermediate, measureUniqueFrames: false, ct, tools).ConfigureAwait(false);
                req = req with { SourcePath = intermediate, Trim = null, InterpolateTo = null, TargetFps = interpolateTo, MethodId = methodAfter, AudioTrack = 0 };
            }

            string deliveryTemp = TempPathFor(req.OutputPath, job.Id);
            temps.Add(deliveryTemp);
            string? masterFinal = null, masterTemp = null;
            if (catalog.Get(req.MethodId).Kind == MethodKind.Master)
            {
                masterFinal = req.MasterOutputPath ?? DefaultMasterPath(req.OutputPath);
                masterTemp = TempPathFor(masterFinal, job.Id);
                temps.Add(masterTemp);
            }
            var plan = Planner.Plan(req with { MasterOutputPath = masterFinal }, source, encoders, catalog, deliveryTemp, masterTemp);
            var warnings = plan.Warnings.ToList();
            if (catalogProblem != null)
                warnings.Add(catalogProblem);
            job = job with { ResolvedMethod = plan.Method.Id, Explanation = [.. notes, .. plan.Explanation], Warnings = warnings };

            EnsureDiskSpace(req.OutputPath, plan, source.Media);
            foreach (string folder in temps.Select(Path.GetDirectoryName).Distinct()!)
                Directory.CreateDirectory(folder!);

            // Process
            var state = plan.ReencodesVideo ? JobState.Encoding : JobState.Processing;
            job = job with { State = state };
            foreach (var step in plan.Steps)
            {
                var parser = new ProgressParser(plan.ExpectedDurationSeconds, plan.OutputFps?.Value);
                string stage = plan.ReencodesVideo ? $"Encoding with {plan.Encoder}" : "Copying the original video";
                progress?.Report(JobProgress.Start(state, stage));
                if (step.Blend is { } blend)
                {
                    string blurStage = "Blending motion blur and encoding";
                    var sw2 = Stopwatch.StartNew();
                    var blurred = await Blur.MotionBlurRunner.RunAsync(tools, blend, (done, total) =>
                    {
                        double fraction = total > 0 ? Math.Min(0.999, (double)done / total) : 0;
                        double fps = sw2.Elapsed.TotalSeconds > 0 ? done / sw2.Elapsed.TotalSeconds : 0;
                        TimeSpan? remaining = done > 10 && total > done && fps > 0 ? TimeSpan.FromSeconds((total - done) / fps) : null;
                        progress?.Report(new JobProgress(state, blurStage, fraction, done, total, fps, 0, sw.Elapsed, remaining));
                    }, ct, RenderPriority).ConfigureAwait(false);
                    job = job with { Explanation = [.. job.Explanation, $"Motion blur done: {blurred.FramesIn} frames in, {blurred.FramesOut} out; {blurred.Cuts} scene cut(s) detected, nothing blended across them."] };
                    continue;
                }
                var result = await ToolRunner.RunAsync(tools.FFmpeg, step.Args, ct, onStdOutLine: line =>
                {
                    if (parser.Feed(line))
                        progress?.Report(new JobProgress(state, stage, parser.Fraction, parser.Frame, parser.TotalFrames, parser.Fps, parser.Speed,
                            sw.Elapsed, parser.Remaining(sw.Elapsed)));
                }, priority: RenderPriority).ConfigureAwait(false);
                if (!result.Ok)
                    throw Classify(result, step.Name);
            }

            // Validate every output before anything is moved into place.
            job = job with { State = JobState.Validating };
            progress?.Report(new JobProgress(JobState.Validating, "Checking the result", 1, 0, null, 0, 0, sw.Elapsed, null));
            var reports = new List<(OutputExpectation Exp, ValidationReport Report)>();
            foreach (var exp in plan.Outputs)
            {
                var report = await OutputValidator.ValidateAsync(exp, tools, ct).ConfigureAwait(false);
                reports.Add((exp, report));
                if (!report.Passed)
                    throw new SqeException(SqeError.ValidationFailed,
                        $"The {exp.Role} file did not pass its checks, so it was not saved: " + string.Join(" ", report.Failures.Select(f => f.Detail)));
            }

            // Promote: temp → final, never replacing an existing file.
            var outputs = new List<JobOutput>();
            foreach (var (exp, report) in reports)
            {
                string final = exp.Role == "master" ? masterFinal! : req.OutputPath;
                string placed = Promote(exp.WritePath, final);
                temps.Remove(exp.WritePath);
                outputs.Add(new JobOutput(exp.Role, placed, new FileInfo(placed).Length, report with { Path = placed }));
            }
            progress?.Report(new JobProgress(JobState.Completed, "Done", 1, 0, null, 0, 0, sw.Elapsed, TimeSpan.Zero));
            return job with { State = JobState.Completed, Outputs = outputs, FinishedAt = DateTime.UtcNow };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return job with { State = JobState.Canceled, Error = "Canceled. The original footage is unchanged.", ErrorKind = SqeError.Canceled, FinishedAt = DateTime.UtcNow };
        }
        catch (SqeException e)
        {
            return job with { State = JobState.Failed, Error = e.Message + " The original footage is unchanged.", ErrorKind = e.Kind, FinishedAt = DateTime.UtcNow };
        }
        catch (IOException e) when (IsDiskFull(e))
        {
            return job with { State = JobState.Failed, Error = "The disk is full. Free some space and retry; the original footage is unchanged.", ErrorKind = SqeError.DiskFull, FinishedAt = DateTime.UtcNow };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return job with { State = JobState.Failed, Error = $"{e.Message} The original footage is unchanged.", ErrorKind = SqeError.ToolFailed, FinishedAt = DateTime.UtcNow };
        }
        finally
        {
            foreach (string t in temps)
                TryDelete(t);
            if (workDir != null)
            {
                try { Directory.Delete(workDir, recursive: true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>A temporary name beside the final file (same volume, so the final move is a rename).</summary>
    public static string TempPathFor(string finalPath, string jobId)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(finalPath))!;
        return Path.Combine(dir, Path.GetFileNameWithoutExtension(finalPath) + TempMarker + jobId + ".mp4");
    }

    public static string DefaultMasterPath(string deliveryPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(deliveryPath))!, Path.GetFileNameWithoutExtension(deliveryPath) + " (master).mp4");

    /// <summary>Moves the validated file to its name; when that name is taken, " (2)", " (3)"… is added (nothing is overwritten).</summary>
    public static string Promote(string temp, string final)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(final))!, stem = Path.GetFileNameWithoutExtension(final), ext = Path.GetExtension(final);
        for (int n = 1; n < 1000; n++)
        {
            string candidate = n == 1 ? Path.GetFullPath(final) : Path.Combine(dir, $"{stem} ({n}){ext}");
            if (File.Exists(candidate))
                continue;
            try
            {
                File.Move(temp, candidate, overwrite: false);
                return candidate;
            }
            catch (IOException) when (File.Exists(candidate)) { } // taken between the check and the move
        }
        throw new SqeException(SqeError.InvalidRequest, $"Could not find a free name for {final}.");
    }

    static void EnsureDiskSpace(string outputPath, ProcessingPlan plan, MediaInfo media)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(outputPath));
            if (root == null)
                return;
            var drive = new DriveInfo(root);
            // Generous: the estimate when known, else the source's size per output, times 1.5, plus 200 MB.
            long need = (long)((plan.EstimatedBytes ?? media.SizeBytes) * 1.5 * plan.Outputs.Count) + 200L * 1024 * 1024;
            if (drive.IsReady && drive.AvailableFreeSpace < need)
                throw new SqeException(SqeError.DiskFull,
                    $"There may not be enough free space on {root} ({drive.AvailableFreeSpace / 1048576} MB free, about {need / 1048576} MB needed).");
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { } // unknown drive kinds: no check
    }

    static SqeException Classify(ToolResult r, string step)
    {
        string err = r.StdErrTail;
        if (err.Contains("No space left", StringComparison.OrdinalIgnoreCase) || err.Contains("There is not enough space", StringComparison.OrdinalIgnoreCase))
            return new SqeException(SqeError.DiskFull, "The disk filled up during the export. Free some space and retry.");
        if (err.Contains("Cannot load", StringComparison.OrdinalIgnoreCase) || err.Contains("No capable devices", StringComparison.OrdinalIgnoreCase)
            || err.Contains("OpenEncodeSessionEx failed", StringComparison.Ordinal) || err.Contains("Error initializing output stream", StringComparison.Ordinal))
            return new SqeException(SqeError.EncoderUnavailable, $"The encoder could not start (driver or card): {LastLine(err)}. Retry with another encoder.");
        if (err.Contains("Invalid data found", StringComparison.Ordinal) || err.Contains("moov atom not found", StringComparison.Ordinal))
            return new SqeException(SqeError.CorruptInput, $"The source could not be read completely: {LastLine(err)}");
        return new SqeException(SqeError.ToolFailed, $"FFmpeg stopped during {step} (exit code {r.ExitCode}): {LastLine(err)}");
    }

    static string LastLine(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "no details";

    static bool IsDiskFull(IOException e) => (e.HResult & 0xFFFF) is 0x70 or 0x27 || e.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase);

    static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
