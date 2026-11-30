// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Diagnostics;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Blur;

/// <summary>Motion blur choices (spec §53). Fast mode blends real frames; interpolation-assisted blur needs RIFE (planned).</summary>
public sealed record MotionBlurOptions
{
    /// <summary>Shutter angle for high-frame-rate sources reduced to the output rate: 180° covers half of each output frame's time.</summary>
    public double ShutterAngle { get; init; } = 180;
    /// <summary>Frames blended per output frame when the rate stays the same (Fast mode at 60 → 60; more = stronger trails).</summary>
    public int InPlaceFrames { get; init; } = 3;
    public BlurWeighting Weighting { get; init; } = BlurWeighting.GaussianSymmetric;
    /// <summary>Never blend across a detected cut (smearing two shots together).</summary>
    public bool SceneCutProtection { get; init; } = true;

    public void Validate()
    {
        if (ShutterAngle is <= 0 or > 360)
            throw new SqeException(SqeError.InvalidRequest, "The shutter angle must be between 1 and 360 degrees.");
        if (InPlaceFrames is < 1 or > 16)
            throw new SqeException(SqeError.InvalidRequest, "Between 1 and 16 frames can be blended in place.");
    }
}

/// <summary>A blur pass: a decoder writing raw frames, the blender, an encoder reading them.</summary>
public sealed record BlendSpec(IReadOnlyList<string> DecoderArgs, IReadOnlyList<string> EncoderArgs, BlendConfig Config, long ExpectedOutputFrames);

/// <summary>
/// Runs a <see cref="BlendSpec"/>: ffmpeg (decode, colour, timing, composition) → raw yuv420p frames → <see cref="TemporalBlender"/>
/// → raw frames → ffmpeg (encode, audio, MP4). Memory stays at a few frames; cancellation ends both processes.
/// </summary>
public static class MotionBlurRunner
{
    public sealed record Result(long FramesIn, long FramesOut, long Cuts);

    public static async Task<Result> RunAsync(FfTools tools, BlendSpec spec, Action<long, long>? progress, CancellationToken ct,
        ProcessPriorityClass priority = ProcessPriorityClass.BelowNormal)
    {
        var blender = new TemporalBlender(spec.Config);
        using var decoder = Start(tools.FFmpeg, spec.DecoderArgs, redirectIn: false, priority);
        using var encoder = Start(tools.FFmpeg, spec.EncoderArgs, redirectIn: true, priority);
        var decErr = Tail(decoder);
        var encErr = Tail(encoder);
        using var reg = ct.Register(() => { Kill(decoder); Kill(encoder); });

        int size = spec.Config.FrameBytes;
        var frame = new byte[size];
        long framesIn = 0;
        var input = decoder.StandardOutput.BaseStream;
        var output = encoder.StandardInput.BaseStream;
        try
        {
            while (true)
            {
                int filled = 0;
                while (filled < size)
                {
                    int n = await input.ReadAsync(frame.AsMemory(filled, size - filled), ct).ConfigureAwait(false);
                    if (n == 0)
                        break;
                    filled += n;
                }
                if (filled == 0)
                    break;
                if (filled < size)
                    throw new SqeException(SqeError.ToolFailed, $"The decoder stopped in the middle of a frame ({filled} of {size} bytes).");
                framesIn++;
                foreach (var o in blender.Push(frame))
                {
                    await output.WriteAsync(o, ct).ConfigureAwait(false);
                    blender.Recycle(o);
                }
                progress?.Invoke(blender.FramesOut, spec.ExpectedOutputFrames);
            }
            foreach (var o in blender.Flush())
                await output.WriteAsync(o, ct).ConfigureAwait(false);
            progress?.Invoke(blender.FramesOut, spec.ExpectedOutputFrames);
        }
        catch (IOException) when (encoder.HasExited)
        {
            // the encoder stopped early: its own error is reported below
        }
        finally
        {
            try { output.Close(); } catch (IOException) { }
        }
        await Task.WhenAll(decoder.WaitForExitAsync(CancellationToken.None), encoder.WaitForExitAsync(CancellationToken.None)).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (decoder.ExitCode != 0)
            throw new SqeException(SqeError.ToolFailed, $"Decoding for motion blur failed (exit {decoder.ExitCode}): {Last(await decErr)}");
        if (encoder.ExitCode != 0)
            throw new SqeException(SqeError.ToolFailed, $"Encoding after motion blur failed (exit {encoder.ExitCode}): {Last(await encErr)}");
        if (framesIn == 0)
            throw new SqeException(SqeError.CorruptInput, "The source gave no frames to blend.");
        return new Result(framesIn, blender.FramesOut, blender.CutsDetected);
    }

    static Process Start(string exe, IReadOnlyList<string> args, bool redirectIn, ProcessPriorityClass priority)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = !redirectIn,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string a in args)
            psi.ArgumentList.Add(a);
        var p = Process.Start(psi) ?? throw new SqeException(SqeError.ToolMissing, $"Could not start {Path.GetFileName(exe)}.");
        try { p.PriorityClass = priority; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException) { }
        if (!redirectIn)
            p.StandardInput.Close(); // the decoder reads no keys
        return p;
    }

    static async Task<string> Tail(Process p)
    {
        var lines = new Queue<string>();
        while (await p.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            lines.Enqueue(line);
            if (lines.Count > 40)
                lines.Dequeue();
        }
        return string.Join('\n', lines);
    }

    static string Last(string s) => s.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "no details";

    static void Kill(Process p)
    {
        try
        {
            if (!p.HasExited)
                p.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
}
