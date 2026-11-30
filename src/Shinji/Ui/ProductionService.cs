// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using Shinji.Quality.Encoding;
using Shinji.Quality.Jobs;
using Shinji.Quality.Tooling;

namespace Shinji.Ui;

/// <summary>
/// The one render queue of the window (spec §31): TikTok Studio adds to it, the Production page shows and steers it.
/// Encoder detection runs once, in the background, the first time anything needs it; the queue is saved under
/// %LOCALAPPDATA%\Shinji\render-queue.json, so export history survives restarts.
/// </summary>
public sealed class ProductionService : IDisposable
{
    public FfTools? Tools { get; } = FfTools.Default;
    Task<IReadOnlyList<EncoderStatus>>? _encoders;
    Task<RenderQueue?>? _queue;
    RenderQueue? _ready;

    public event Action<RenderJob>? JobChanged;
    public event Action<bool>? PausedChanged;

    /// <summary>The encoders that really start on this PC (detected once).</summary>
    public Task<IReadOnlyList<EncoderStatus>> EncodersAsync() =>
        _encoders ??= Tools == null ? Task.FromResult<IReadOnlyList<EncoderStatus>>([]) : EncoderCatalog.DetectAsync(Tools);

    /// <summary>The queue, created (and its saved jobs loaded) on first use; null without FFmpeg.</summary>
    public Task<RenderQueue?> QueueAsync() => _queue ??= CreateAsync();

    public RenderQueue? Queue => _ready;

    async Task<RenderQueue?> CreateAsync()
    {
        if (Tools == null)
            return null;
        var encoders = await EncodersAsync();
        var q = new RenderQueue(new JobRunner(Tools, encoders), Path.Combine(Settings.SettingsStore.AppDataDir, "render-queue.json"));
        q.JobChanged += j => JobChanged?.Invoke(j);
        q.PausedChanged += p => PausedChanged?.Invoke(p);
        q.Start();
        _ready = q;
        return q;
    }

    /// <summary>The window closes: a running export is canceled (its partial file removed, the source untouched).</summary>
    public void Dispose() => _ready?.Dispose();
}
