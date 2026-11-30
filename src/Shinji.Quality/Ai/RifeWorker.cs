// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
//
// AI frame interpolation with rife-ncnn-vulkan (MIT, nihui/rife-ncnn-vulkan; RIFE by hzwer et al., MIT), run as a separate
// process: a GPU driver crash or an out-of-memory ends only this worker, never the recorder or the window.
using System.Globalization;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Ai;

/// <summary>Where the RIFE runtime and its models are: SHINJI_RIFE_EXE / SHINJI_RIFE_MODELS, else ai\rife beside the program.</summary>
public sealed record RifeRuntime(string Executable, string ModelsDir)
{
    public const string DefaultModel = "rife-v4.6";

    public static RifeRuntime? Find()
    {
        string exe = OperatingSystem.IsWindows() ? "rife-ncnn-vulkan.exe" : "rife-ncnn-vulkan";
        if (Environment.GetEnvironmentVariable("SHINJI_RIFE_EXE") is { Length: > 0 } e && File.Exists(e))
        {
            string models = Environment.GetEnvironmentVariable("SHINJI_RIFE_MODELS") is { Length: > 0 } m ? m : Path.Combine(Path.GetDirectoryName(e)!, "models");
            return Directory.Exists(models) ? new RifeRuntime(e, models) : null;
        }
        string dir = Path.Combine(AppContext.BaseDirectory, "ai", "rife");
        string candidate = Path.Combine(dir, exe), modelsDir = Path.Combine(dir, "models");
        return File.Exists(candidate) && Directory.Exists(modelsDir) ? new RifeRuntime(candidate, modelsDir) : null;
    }

    /// <summary>The model folder; only v4 models support arbitrary frame counts (any rate change), the default is v4.6.</summary>
    public string ModelPath(string model = DefaultModel)
    {
        string path = Path.Combine(ModelsDir, model);
        if (!Directory.Exists(path))
            throw new SqeException(SqeError.ToolMissing, $"The RIFE model '{model}' is not installed in {ModelsDir}.");
        return path;
    }
}

/// <summary>
/// Interpolates a clip to a higher frame rate with RIFE: real in-between frames, never repeated ones (spec §14, §52).
/// Frames on both sides of a scene cut are never morphed into each other: those in-between frames are replaced by the
/// nearer real frame. The result is a lossless intermediate (x264 QP 0) with the source's audio, which the normal export
/// then encodes once.
/// </summary>
public static class RifeWorker
{
    public sealed record Result(string IntermediatePath, int SourceFrames, int OutputFrames, int CutFramesKept, Rational OutputRate, TimeSpan Elapsed);

    /// <param name="workDir">An empty folder for the image sequences the runtime needs (deleted by the caller).</param>
    /// <param name="progress">0..1 and a stage name.</param>
    public static async Task<Result> InterpolateAsync(FfTools tools, RifeRuntime runtime, string source, VideoStreamInfo video, TrimRange? trim,
        int audioTrack, bool hasAudio, Rational sourceRate, Rational target, string workDir, string intermediatePath,
        Action<double, string>? progress = null, CancellationToken ct = default, string model = RifeRuntime.DefaultModel, int gpu = -2,
        double sceneThreshold = 0.35)
    {
        if (target.Value <= sourceRate.Value * 1.001)
            throw new SqeException(SqeError.InvalidRequest, $"The clip already has {sourceRate.Display} fps; its real motion is kept, not re-invented.");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string modelPath = runtime.ModelPath(model);
        string inDir = Path.Combine(workDir, "in"), outDir = Path.Combine(workDir, "out");
        Directory.CreateDirectory(inDir);
        Directory.CreateDirectory(outDir);
        var trimArgs = new List<string>();
        if (trim is { StartSeconds: > 0 })
            trimArgs.AddRange(["-ss", trim.StartSeconds.ToString("0.###", CultureInfo.InvariantCulture)]);
        if (trim?.EndSeconds is { } end)
            trimArgs.AddRange(["-t", (end - trim.StartSeconds).ToString("0.###", CultureInfo.InvariantCulture)]);

        // 1. Scene cuts (FFmpeg's scene score), as the index of the first frame of each new shot.
        progress?.Invoke(0, "Finding scene cuts");
        var cutStarts = new HashSet<int>();
        var scd = new List<string> { "-hide_banner", "-nostats", "-v", "info" };
        scd.AddRange(trimArgs);
        scd.AddRange(["-i", source, "-map", "0:v:0", "-vf", $"fps={sourceRate},select='gt(scene\\,{sceneThreshold.ToString("0.##", CultureInfo.InvariantCulture)})',showinfo", "-f", "null", "-"]);
        await ToolRunner.RunAsync(tools.FFmpeg, scd, ct, onStdErrLine: line =>
        {
            int k = line.IndexOf("pts_time:", StringComparison.Ordinal);
            if (k >= 0 && line.Contains("Parsed_showinfo", StringComparison.Ordinal))
            {
                string v = new string(line.AsSpan(k + 9).ToArray().TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double t))
                    lock (cutStarts) cutStarts.Add((int)Math.Round(t * sourceRate.Value));
            }
        }).ConfigureAwait(false);

        // 2. Real frames out as RGB at a constant rate, colours normalised to BT.709 first (HDR tone mapped).
        progress?.Invoke(0.05, "Reading frames");
        var color = FilterGraph.ColorToBt709(video, out _);
        var vf = new List<string>(color) { $"fps={sourceRate}", "scale=in_color_matrix=bt709:in_range=tv", "format=rgb24" };
        var extract = new List<string> { "-hide_banner", "-v", "error", "-nostats" };
        extract.AddRange(trimArgs);
        extract.AddRange(["-i", source, "-map", "0:v:0", "-vf", string.Join(',', vf), "-compression_level", "1", Path.Combine(inDir, "%08d.png")]);
        var ex = await ToolRunner.RunAsync(tools.FFmpeg, extract, ct, priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        if (!ex.Ok)
            throw new SqeException(SqeError.ToolFailed, "Frames could not be read for interpolation: " + ex.StdErrTail.Split('\n').LastOrDefault());
        int n = Directory.GetFiles(inDir, "*.png").Length;
        if (n < 2)
            throw new SqeException(SqeError.UnsupportedInput, "Interpolation needs at least two frames.");
        int frames = (int)Math.Round(n * target.Value / sourceRate.Value);

        // 3. RIFE (one line per frame on stderr with -v: that is the progress).
        progress?.Invoke(0.1, $"AI interpolation (RIFE {model.Replace("rife-", "")})");
        int done = 0;
        var rifeArgs = new List<string> { "-i", inDir, "-o", outDir, "-m", modelPath, "-n", frames.ToString(CultureInfo.InvariantCulture), "-f", "%08d.png", "-v" };
        if (gpu != -2)
            rifeArgs.AddRange(["-g", gpu.ToString(CultureInfo.InvariantCulture)]);
        var rife = await ToolRunner.RunAsync(runtime.Executable, rifeArgs, ct, onStdErrLine: line =>
        {
            if (line.EndsWith(" done", StringComparison.Ordinal))
                progress?.Invoke(0.1 + 0.75 * Math.Min(1, Interlocked.Increment(ref done) / (double)frames), $"AI interpolation (RIFE {model.Replace("rife-", "")})");
        }, priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        int made = Directory.GetFiles(outDir, "*.png").Length;
        if (AiRuntime.LoadFailure("AI frame interpolation (RIFE)", rife.ExitCode) is { } load)
            throw load;
        if (!rife.Ok || made != frames)
            throw new SqeException(SqeError.ToolFailed,
                $"RIFE did not finish ({made} of {frames} frames; exit {rife.ExitCode}): {rife.StdErrTail.Split('\n').LastOrDefault(l => !l.EndsWith(" done", StringComparison.Ordinal))}");

        // 4. Scene-cut protection: an in-between frame whose two real frames are in different shots becomes the nearer real frame.
        int kept = 0;
        double scale = (double)n / frames;
        for (int i = 0; i < frames; i++)
        {
            double fx = i * scale; // the runtime's own mapping (main.cpp): output i lies between real frames floor(fx) and +1
            int sx = (int)Math.Floor(fx);
            double frac = fx - sx;
            if (sx >= n - 1)
                continue; // the end: a copy of the last real frame
            if (frac <= 1e-6 || !cutStarts.Contains(sx + 1))
                continue;
            string real = Path.Combine(inDir, $"{(frac < 0.5 ? sx + 1 : sx + 2):D8}.png");
            File.Copy(real, Path.Combine(outDir, $"{i + 1:D8}.png"), overwrite: true);
            kept++;
        }

        // 5. Lossless intermediate with the source's audio (the export encodes once from it).
        progress?.Invoke(0.88, "Writing the interpolated frames");
        var enc = new List<string> { "-hide_banner", "-v", "error", "-nostats", "-y", "-framerate", target.ToString(), "-i", Path.Combine(outDir, "%08d.png") };
        if (hasAudio)
        {
            enc.AddRange(trimArgs);
            enc.AddRange(["-i", source]);
        }
        enc.AddRange(["-map", "0:v:0"]);
        if (hasAudio)
            enc.AddRange(["-map", $"1:a:{audioTrack}", "-c:a", "copy"]);
        enc.AddRange(["-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p," + FilterGraph.Bt709Frames, "-c:v", "libx264", "-qp", "0", "-preset", "ultrafast",
            "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv", intermediatePath]);
        var w = await ToolRunner.RunAsync(tools.FFmpeg, enc, ct, priority: System.Diagnostics.ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        if (!w.Ok)
            throw new SqeException(SqeError.ToolFailed, "The interpolated frames could not be written: " + w.StdErrTail.Split('\n').LastOrDefault());
        progress?.Invoke(1, "Interpolation done");
        return new Result(intermediatePath, n, frames, kept, target, sw.Elapsed);
    }
}
