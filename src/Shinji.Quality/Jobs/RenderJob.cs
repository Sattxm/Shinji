// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using System.Text.Json.Serialization;
using Shinji.Quality.Planning;
using Shinji.Quality.Validation;

namespace Shinji.Quality.Jobs;

/// <summary>The states a job really passes through (spec §31). Nothing is shown as further along than it is.</summary>
public enum JobState { Pending, Preparing, Processing, Encoding, Validating, Completed, Paused, Canceled, Failed, Interrupted }

/// <summary>Measured progress of a running job (from FFmpeg's own progress output; never simulated).</summary>
public sealed record JobProgress(JobState State, string Stage, double Fraction, long Frame, long? TotalFrames, double ProcessingFps,
    double Speed, TimeSpan Elapsed, TimeSpan? Remaining)
{
    public static JobProgress Start(JobState state, string stage) => new(state, stage, 0, 0, null, 0, 0, TimeSpan.Zero, null);
}

/// <summary>A finished output: where it is now and what was verified about it.</summary>
public sealed record JobOutput(string Role, string Path, long Bytes, ValidationReport Validation);

/// <summary>
/// One export as it was frozen when it was queued: the request cannot change under a running render, so what the user
/// sees in the queue is exactly what is being made.
/// </summary>
public sealed record RenderJob
{
    public required string Id { get; init; }
    public required ExportRequest Request { get; init; }
    public DateTime QueuedAt { get; init; } = DateTime.UtcNow;
    public JobState State { get; init; } = JobState.Pending;
    public string? ResolvedMethod { get; init; }
    public IReadOnlyList<string> Explanation { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<JobOutput> Outputs { get; init; } = [];
    public string? Error { get; init; }
    public SqeError? ErrorKind { get; init; }
    public DateTime? StartedAt { get; init; }
    public DateTime? FinishedAt { get; init; }
    [JsonIgnore]
    public JobProgress? Progress { get; init; }

    public static RenderJob Create(ExportRequest request) => new() { Id = Guid.NewGuid().ToString("N")[..12], Request = request };
}

/// <summary>Reads FFmpeg's -progress lines (key=value blocks ending with progress=continue/end).</summary>
public sealed class ProgressParser(double expectedSeconds, double? expectedFps)
{
    readonly Dictionary<string, string> _block = new(StringComparer.Ordinal);

    public long Frame { get; private set; }
    public double OutSeconds { get; private set; }
    public double Fps { get; private set; }
    public double Speed { get; private set; }
    public bool Ended { get; private set; }

    /// <summary>Feeds one line; true when a block completed (values updated).</summary>
    public bool Feed(string line)
    {
        int eq = line.IndexOf('=');
        if (eq <= 0)
            return false;
        string key = line[..eq].Trim(), value = line[(eq + 1)..].Trim();
        if (key != "progress")
        {
            _block[key] = value;
            return false;
        }
        if (_block.TryGetValue("frame", out var f) && long.TryParse(f, out long frame))
            Frame = frame;
        // out_time_us is microseconds; out_time_ms is also microseconds in FFmpeg (a historical misnomer)
        if (_block.TryGetValue("out_time_us", out var us) && long.TryParse(us, out long micro) && micro >= 0)
            OutSeconds = micro / 1_000_000.0;
        else if (_block.TryGetValue("out_time_ms", out var ms) && long.TryParse(ms, out long micro2) && micro2 >= 0)
            OutSeconds = micro2 / 1_000_000.0;
        if (_block.TryGetValue("fps", out var fp) && double.TryParse(fp, NumberStyles.Float, CultureInfo.InvariantCulture, out double fps))
            Fps = fps;
        if (_block.TryGetValue("speed", out var sp) && double.TryParse(sp.TrimEnd('x'), NumberStyles.Float, CultureInfo.InvariantCulture, out double speed))
            Speed = speed;
        Ended = value == "end";
        _block.Clear();
        return true;
    }

    /// <summary>Done share from the output time reached against the expected duration (0..1).</summary>
    public double Fraction => Ended ? 1 : expectedSeconds > 0 ? Math.Clamp(OutSeconds / expectedSeconds, 0, 0.999) : 0;

    public long? TotalFrames => expectedFps is { } f && expectedSeconds > 0 ? (long)Math.Round(f * expectedSeconds) : null;

    /// <summary>Remaining time from the throughput measured so far (null until there is enough to measure).</summary>
    public TimeSpan? Remaining(TimeSpan elapsed)
    {
        if (Ended)
            return TimeSpan.Zero;
        if (OutSeconds <= 0.25 || elapsed.TotalSeconds < 1 || expectedSeconds <= 0)
            return null;
        double rate = OutSeconds / elapsed.TotalSeconds; // media seconds per wall second
        return TimeSpan.FromSeconds(Math.Max(0, (expectedSeconds - OutSeconds) / rate));
    }
}
