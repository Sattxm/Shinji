// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
//
// AI upscaling and restoration with realesrgan-ncnn-vulkan (MIT, xinntao/Real-ESRGAN-ncnn-vulkan; Real-ESRGAN models
// BSD-3-Clause), run as a separate process so a GPU driver crash or out-of-memory ends only this worker.
using System.Diagnostics;
using System.Globalization;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Ai;

/// <summary>What the footage looks like, which decides the model (spec §50: realistic games, stylized games, anime).</summary>
public enum UpscaleContent { Realistic, Stylized, Anime }

/// <summary>Speed against detail (spec §50).</summary>
public enum UpscaleQuality { Fast, Balanced, HighQuality, MaximumDetail }

public sealed record UpscaleOptions
{
    public UpscaleContent Content { get; init; } = UpscaleContent.Realistic;
    public UpscaleQuality Quality { get; init; } = UpscaleQuality.Balanced;
    /// <summary>The smallest output size wanted (short side); the scale is chosen to reach it. 0: the model's own scale.</summary>
    public int TargetShortSide { get; init; }
    /// <summary>GPU index (-2: the runtime's choice).</summary>
    public int Gpu { get; init; } = -2;
}

/// <summary>Where realesrgan-ncnn-vulkan and its models are: SHINJI_REALESRGAN_EXE / _MODELS, else ai\realesrgan beside the program.</summary>
public sealed record RealEsrganRuntime(string Executable, string ModelsDir)
{
    public static RealEsrganRuntime? Find()
    {
        string exe = OperatingSystem.IsWindows() ? "realesrgan-ncnn-vulkan.exe" : "realesrgan-ncnn-vulkan";
        if (Environment.GetEnvironmentVariable("SHINJI_REALESRGAN_EXE") is { Length: > 0 } e && File.Exists(e))
        {
            string models = Environment.GetEnvironmentVariable("SHINJI_REALESRGAN_MODELS") is { Length: > 0 } m ? m : Path.Combine(Path.GetDirectoryName(e)!, "models");
            return Directory.Exists(models) ? new RealEsrganRuntime(e, models) : null;
        }
        string dir = Path.Combine(AppContext.BaseDirectory, "ai", "realesrgan");
        return File.Exists(Path.Combine(dir, exe)) && Directory.Exists(Path.Combine(dir, "models"))
            ? new RealEsrganRuntime(Path.Combine(dir, exe), Path.Combine(dir, "models"))
            : null;
    }

    public bool HasModel(string name) =>
        File.Exists(Path.Combine(ModelsDir, name + ".param")) && File.Exists(Path.Combine(ModelsDir, name + ".bin"));
}

/// <summary>A model and scale picked for a clip, with the reason in words.</summary>
public sealed record UpscaleChoice(string Model, int Scale, bool Tta, string Description);

/// <summary>
/// Upscales a clip frame by frame with Real-ESRGAN (spec §50). Frames are read once at the source size, upscaled in
/// chunks and streamed straight into the encoder, so the disk holds at most one chunk of large frames. A chunk that runs
/// out of GPU memory is retried with smaller tiles. The result is a lossless intermediate (x264 QP 0) with the source's
/// audio; the export then scales it to the delivery size (with a larger result that downscale is AI supersampling, §51).
/// </summary>
public static class RealEsrganWorker
{
    public sealed record Result(string IntermediatePath, int Frames, int Width, int Height, UpscaleChoice Choice, int TileRetries, TimeSpan Elapsed);

    const int ChunkFrames = 48;

    /// <summary>The model and scale for these options and this source (only models that are installed).</summary>
    public static UpscaleChoice Choose(UpscaleOptions o, int sourceShortSide, RealEsrganRuntime runtime)
    {
        int Needed() => o.TargetShortSide <= 0 ? 2 : Math.Clamp((int)Math.Ceiling((double)o.TargetShortSide / Math.Max(1, sourceShortSide)), 2, 4);
        UpscaleChoice pick = (o.Quality, o.Content) switch
        {
            (UpscaleQuality.Fast, _) => new("realesr-animevideov3-x2", 2, false, "fast video model, 2×"),
            (UpscaleQuality.Balanced, _) => new($"realesr-animevideov3-x{Needed()}", Needed(), false, $"video model, {Needed()}× (the smallest scale that reaches the output size)"),
            (UpscaleQuality.HighQuality, UpscaleContent.Anime) => new("realesrgan-x4plus-anime", 4, false, "anime/illustration model, 4×"),
            (UpscaleQuality.HighQuality, _) => new("realesrgan-x4plus", 4, false, "general model for realistic footage, 4×"),
            (UpscaleQuality.MaximumDetail, UpscaleContent.Anime) => new("realesrgan-x4plus-anime", 4, true, "anime/illustration model, 4×, with test-time augmentation (about 8× slower)"),
            (UpscaleQuality.MaximumDetail, _) => new("realesrgan-x4plus", 4, true, "general model, 4×, with test-time augmentation (about 8× slower)"),
            _ => new("realesrgan-x4plus", 4, false, "general model, 4×"),
        };
        if (!runtime.HasModel(pick.Model))
            throw new SqeException(SqeError.ToolMissing, $"The Real-ESRGAN model '{pick.Model}' is not installed in {runtime.ModelsDir}.");
        return pick;
    }

    public static async Task<Result> UpscaleAsync(FfTools tools, RealEsrganRuntime runtime, string source, VideoStreamInfo video, TrimRange? trim,
        int audioTrack, bool hasAudio, Rational rate, UpscaleOptions options, string workDir, string intermediatePath,
        Action<double, string>? progress = null, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var choice = Choose(options, Math.Min(video.DisplayWidth, video.DisplayHeight), runtime);
        int outW = video.DisplayWidth * choice.Scale, outH = video.DisplayHeight * choice.Scale;
        if ((long)outW * outH > 8192L * 8192)
            throw new SqeException(SqeError.InvalidRequest, $"Upscaling {video.DisplayWidth}×{video.DisplayHeight} by {choice.Scale}× would be {outW}×{outH}, beyond what can be encoded; choose Fast or Balanced.");
        string inDir = Path.Combine(workDir, "src"), chunkIn = Path.Combine(workDir, "chunk-in"), chunkOut = Path.Combine(workDir, "chunk-out");
        Directory.CreateDirectory(inDir);
        var trimArgs = TrimArgs(trim);

        // 1. Real frames out once, at the source size, colours normalised to BT.709 (HDR tone mapped).
        progress?.Invoke(0, "Reading frames");
        var vf = new List<string>(FilterGraph.ColorToBt709(video, out _)) { $"fps={rate}", "scale=in_color_matrix=bt709:in_range=tv", "format=rgb24" };
        var extract = new List<string> { "-hide_banner", "-v", "error", "-nostats" };
        extract.AddRange(trimArgs);
        extract.AddRange(["-i", source, "-map", "0:v:0", "-vf", string.Join(',', vf), "-compression_level", "1", Path.Combine(inDir, "%08d.png")]);
        var ex = await ToolRunner.RunAsync(tools.FFmpeg, extract, ct, priority: ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
        if (!ex.Ok)
            throw new SqeException(SqeError.ToolFailed, "Frames could not be read for upscaling: " + ex.StdErrTail.Split('\n').LastOrDefault());
        var frames = Directory.GetFiles(inDir, "*.png").Order(StringComparer.Ordinal).ToArray();
        if (frames.Length == 0)
            throw new SqeException(SqeError.UnsupportedInput, "The clip gave no frames to upscale.");

        // 2. The encoder takes PNG frames on its input as they are made (one lossless intermediate).
        var enc = new List<string> { "-hide_banner", "-v", "error", "-nostats", "-y", "-f", "image2pipe", "-framerate", rate.ToString(), "-c:v", "png", "-i", "pipe:0" };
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
        using var encoder = StartEncoder(tools.FFmpeg, enc);
        var encErr = encoder.StandardError.ReadToEndAsync(CancellationToken.None);
        using var killOnCancel = ct.Register(() => { try { if (!encoder.HasExited) encoder.Kill(true); } catch (InvalidOperationException) { } });

        // 3. Chunks: move frames in, upscale, stream the results, delete them.
        int retries = 0, tile = 0;
        var input = encoder.StandardInput.BaseStream;
        try
        {
            for (int start = 0; start < frames.Length; start += ChunkFrames)
            {
                ct.ThrowIfCancellationRequested();
                RecreateDir(chunkIn);
                RecreateDir(chunkOut);
                var chunk = frames.Skip(start).Take(ChunkFrames).ToArray();
                foreach (string f in chunk)
                    File.Move(f, Path.Combine(chunkIn, Path.GetFileName(f)));
                while (true)
                {
                    var args = new List<string> { "-i", chunkIn, "-o", chunkOut, "-m", runtime.ModelsDir, "-n", choice.Model, "-s", choice.Scale.ToString(CultureInfo.InvariantCulture),
                        "-t", tile.ToString(CultureInfo.InvariantCulture), "-f", "png" };
                    if (choice.Tta)
                        args.Add("-x");
                    if (options.Gpu != -2)
                        args.AddRange(["-g", options.Gpu.ToString(CultureInfo.InvariantCulture)]);
                    var r = await ToolRunner.RunAsync(runtime.Executable, args, ct, priority: ProcessPriorityClass.BelowNormal).ConfigureAwait(false);
                    int made = Directory.GetFiles(chunkOut, "*.png").Length;
                    if (AiRuntime.LoadFailure("AI upscaling (Real-ESRGAN)", r.ExitCode) is { } load)
                        throw load;
                    if (r.Ok && made == chunk.Length)
                        break;
                    // Out of video memory (or a driver refusing the allocation): smaller tiles, up to three times (spec §50).
                    bool memory = r.StdErrTail.Contains("vkAllocateMemory", StringComparison.Ordinal) || r.StdErrTail.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
                                  || r.StdErrTail.Contains("vkQueueSubmit failed", StringComparison.Ordinal);
                    if (retries < 3 && (memory || made < chunk.Length))
                    {
                        tile = tile == 0 ? 256 : Math.Max(32, tile / 2);
                        retries++;
                        RecreateDir(chunkOut);
                        continue;
                    }
                    throw new SqeException(SqeError.ToolFailed, $"Real-ESRGAN stopped ({made} of {chunk.Length} frames, exit {r.ExitCode}): {r.StdErrTail.Split('\n').LastOrDefault(l => l.Trim().Length > 0 && !l.TrimEnd().EndsWith('%'))}");
                }
                foreach (string f in chunk)
                {
                    string upscaled = Path.Combine(chunkOut, Path.GetFileName(f));
                    await using (var fs = File.OpenRead(upscaled))
                        await fs.CopyToAsync(input, ct).ConfigureAwait(false);
                }
                progress?.Invoke(Math.Min(0.98, (double)Math.Min(frames.Length, start + ChunkFrames) / frames.Length), $"AI upscaling ({choice.Model}, {choice.Scale}×)");
            }
        }
        catch (IOException) when (encoder.HasExited)
        {
            // reported below with the encoder's own message
        }
        finally
        {
            try { input.Close(); } catch (IOException) { }
        }
        await encoder.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (encoder.ExitCode != 0)
            throw new SqeException(SqeError.ToolFailed, "The upscaled frames could not be written: " + (await encErr).Split('\n').LastOrDefault(l => l.Length > 0));
        progress?.Invoke(1, "Upscaling done");
        return new Result(intermediatePath, frames.Length, outW, outH, choice, retries, sw.Elapsed);
    }

    static List<string> TrimArgs(TrimRange? trim)
    {
        var a = new List<string>();
        if (trim is { StartSeconds: > 0 })
            a.AddRange(["-ss", trim.StartSeconds.ToString("0.###", CultureInfo.InvariantCulture)]);
        if (trim?.EndSeconds is { } end)
            a.AddRange(["-t", (end - trim.StartSeconds).ToString("0.###", CultureInfo.InvariantCulture)]);
        return a;
    }

    static void RecreateDir(string dir)
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);
    }

    static Process StartEncoder(string exe, List<string> args)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string a in args)
            psi.ArgumentList.Add(a);
        var p = Process.Start(psi) ?? throw new SqeException(SqeError.ToolMissing, "Could not start FFmpeg.");
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException) { }
        return p;
    }
}
