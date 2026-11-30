// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Diagnostics;
using System.Text;

namespace Shinji.Quality.Tooling;

/// <summary>Where ffmpeg and ffprobe are, found once: SHINJI_FFMPEG_DIR, the program's ffmpeg\ folder, then PATH.</summary>
public sealed class FfTools
{
    public string FFmpeg { get; }
    public string FFprobe { get; }

    public FfTools(string ffmpeg, string ffprobe)
    {
        FFmpeg = ffmpeg;
        FFprobe = ffprobe;
    }

    static readonly Lazy<FfTools?> _default = new(Find);

    /// <summary>The tools this process uses; null when FFmpeg is not installed beside Shinji or on PATH.</summary>
    public static FfTools? Default => _default.Value;

    /// <summary>The tools, or a clear error naming where they were looked for.</summary>
    public static FfTools Require() => Default ?? throw new SqeException(SqeError.ToolMissing,
        "FFmpeg was not found. Shinji looks in SHINJI_FFMPEG_DIR, in the ffmpeg folder beside the program, then on PATH. " +
        "The installer puts it beside the program; a development checkout runs tools\\get-ffmpeg.ps1 (or installs FFmpeg).");

    static FfTools? Find()
    {
        string exe = OperatingSystem.IsWindows() ? ".exe" : "";
        var folders = new List<string>();
        if (Environment.GetEnvironmentVariable("SHINJI_FFMPEG_DIR") is { Length: > 0 } dir)
            folders.Add(dir);
        folders.Add(Path.Combine(AppContext.BaseDirectory, "ffmpeg"));
        folders.Add(AppContext.BaseDirectory);
        foreach (string folder in folders)
        {
            string ff = Path.Combine(folder, "ffmpeg" + exe), fp = Path.Combine(folder, "ffprobe" + exe);
            if (File.Exists(ff) && File.Exists(fp))
                return new FfTools(ff, fp);
        }
        string? ffOnPath = OnPath("ffmpeg" + exe), fpOnPath = OnPath("ffprobe" + exe);
        return ffOnPath != null && fpOnPath != null ? new FfTools(ffOnPath, fpOnPath) : null;
    }

    static string? OnPath(string name)
    {
        foreach (string part in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(part.Trim('"'), name);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException) { } // a malformed PATH entry
        }
        return null;
    }
}

/// <summary>What a finished tool run gave.</summary>
/// <param name="StdErrTail">The last lines of the error stream (bounded), for error messages and logs.</param>
public sealed record ToolResult(int ExitCode, string StdOut, string StdErrTail, TimeSpan Elapsed)
{
    public bool Ok => ExitCode == 0;
}

/// <summary>
/// Runs a tool with each argument passed separately (never through a shell, so a file name cannot become a command),
/// with its output read line by line, bounded memory, and cancellation that ends the process tree.
/// </summary>
public static class ToolRunner
{
    /// <summary>Most stdout kept (probe JSON of long files fits; progress lines are streamed, not kept).</summary>
    const int MaxStdOut = 64 * 1024 * 1024;
    const int StdErrLines = 60;

    /// <param name="onStdOutLine">Each stdout line as it comes (progress); when given, stdout is not also kept.</param>
    /// <param name="onStdErrLine">Each stderr line as it comes.</param>
    public static async Task<ToolResult> RunAsync(string exe, IEnumerable<string> args, CancellationToken ct = default,
        Action<string>? onStdOutLine = null, Action<string>? onStdErrLine = null, string? workingDirectory = null,
        ProcessPriorityClass? priority = null)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true, // ffmpeg reads keys from stdin otherwise; closed at once
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        if (workingDirectory != null)
            psi.WorkingDirectory = workingDirectory;
        foreach (string a in args)
            psi.ArgumentList.Add(a);

        var sw = Stopwatch.StartNew();
        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new SqeException(SqeError.ToolMissing, $"Could not start {Path.GetFileName(exe)}: {e.Message}");
        }
        if (priority is { } p)
            TrySetPriority(process, p);
        process.StandardInput.Close();

        var stdout = new StringBuilder();
        var stderr = new Queue<string>();
        bool truncated = false;

        Task readOut = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (onStdOutLine != null)
                    onStdOutLine(line);
                else if (stdout.Length + line.Length < MaxStdOut)
                    stdout.Append(line).Append('\n');
                else
                    truncated = true;
            }
        }, CancellationToken.None);
        Task readErr = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                onStdErrLine?.Invoke(line);
                lock (stderr)
                {
                    stderr.Enqueue(line);
                    if (stderr.Count > StdErrLines)
                        stderr.Dequeue();
                }
            }
        }, CancellationToken.None);

        using (ct.Register(() => Kill(process)))
        {
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            await Task.WhenAll(readOut, readErr).ConfigureAwait(false);
        }
        sw.Stop();
        ct.ThrowIfCancellationRequested();
        if (truncated)
            throw new SqeException(SqeError.ToolFailed, $"{Path.GetFileName(exe)} wrote more output than Shinji reads ({MaxStdOut / 1048576} MB).");
        string tail;
        lock (stderr)
            tail = string.Join('\n', stderr);
        return new ToolResult(process.ExitCode, stdout.ToString(), tail, sw.Elapsed);
    }

    static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { } // already gone
        catch (System.ComponentModel.Win32Exception) { }
    }

    static void TrySetPriority(Process process, ProcessPriorityClass priority)
    {
        try
        {
            process.PriorityClass = priority;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException) { }
    }
}
