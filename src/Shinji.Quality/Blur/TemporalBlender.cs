// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
//
// Temporal motion blur by weighted frame accumulation (spec §53). Independent implementation; f0e/blur (GPL-3.0) was
// used as a behavioural reference for the weighting model only.
namespace Shinji.Quality.Blur;

/// <summary>How frames are blended. Every frame is a packed yuv420p picture (Y, then U, then V planes).</summary>
/// <param name="Width">Picture width (even).</param>
/// <param name="Height">Picture height (even).</param>
/// <param name="Decimation">Source frames per output frame: 1 blurs in place (same rate), 2 turns 120 into 60, 4 turns 240 into 60.</param>
/// <param name="Samples">Source frames blended into each output frame (from the shutter angle, or the in-place strength).</param>
/// <param name="Weighting">How the samples are weighted.</param>
/// <param name="SceneCutThreshold">
/// Mean absolute luma difference (0..1) between consecutive frames above which a cut is assumed; frames on the other side
/// of a cut are never blended in. 0 turns protection off.
/// </param>
public sealed record BlendConfig(int Width, int Height, int Decimation, int Samples, BlurWeighting Weighting = BlurWeighting.Equal,
    double SceneCutThreshold = 0.12)
{
    public int FrameBytes => Width * Height * 3 / 2;
    public int LumaBytes => Width * Height;

    public void Validate()
    {
        if (Width < 2 || Height < 2 || Width % 2 != 0 || Height % 2 != 0)
            throw new SqeException(SqeError.InvalidRequest, "Blending needs an even picture size.");
        if (Decimation < 1 || Decimation > 16 || Samples < 1 || Samples > 64)
            throw new SqeException(SqeError.InvalidRequest, "Blur samples must be 1-64 and decimation 1-16.");
        if (SceneCutThreshold is < 0 or > 1)
            throw new SqeException(SqeError.InvalidRequest, "The scene-cut threshold must be between 0 and 1.");
    }
}

/// <summary>
/// Streams frames in and blended frames out. Output frame k is centred on source frame k × Decimation: it averages the
/// <see cref="BlendConfig.Samples"/> source frames around that instant with the configured weights, leaving out frames
/// that belong to another shot (scene-cut protection) and renormalising the weights over the frames kept. Pixels that do
/// not change (a static HUD) come out unchanged, since averaging identical values returns them exactly.
/// Memory is bounded: only the frames inside one window are held.
/// </summary>
public sealed class TemporalBlender
{
    readonly BlendConfig _c;
    readonly int[] _fixedWeights; // 16.16 fixed point, full window
    readonly int _before, _after; // window: centre - _before … centre + _after
    readonly List<(long Index, int Shot, byte[] Data)> _window = [];
    readonly Queue<byte[]> _spare = new();
    long _received;
    long _nextCentre;
    int _shot;
    byte[]? _previousLumaSample;

    public long CutsDetected { get; private set; }
    public long FramesOut { get; private set; }

    public TemporalBlender(BlendConfig config)
    {
        config.Validate();
        _c = config;
        double[] w = BlurWeights.For(config.Weighting, config.Samples);
        _fixedWeights = w.Select(x => (int)Math.Round(x * 65536)).ToArray();
        _before = (config.Samples - 1) / 2;
        _after = config.Samples - 1 - _before;
    }

    /// <summary>Feeds the next source frame (copied); returns the output frames that became complete (may be none).</summary>
    public IEnumerable<byte[]> Push(ReadOnlySpan<byte> frame)
    {
        if (frame.Length != _c.FrameBytes)
            throw new ArgumentException($"A frame must be {_c.FrameBytes} bytes, not {frame.Length}.");
        var sample = LumaSample(frame);
        if (_previousLumaSample != null && _c.SceneCutThreshold > 0 && MeanAbsDiff(_previousLumaSample, sample) > _c.SceneCutThreshold)
        {
            _shot++;
            CutsDetected++;
        }
        _previousLumaSample = sample;
        var copy = _spare.Count > 0 ? _spare.Dequeue() : new byte[_c.FrameBytes];
        frame.CopyTo(copy);
        _window.Add((_received, _shot, copy));
        _received++;
        var outputs = new List<byte[]>();
        while (_nextCentre + _after < _received)
            outputs.Add(Emit(lastKnown: _received - 1));
        Trim();
        return outputs;
    }

    /// <summary>The remaining outputs at the end of the stream (their windows are cut short at the last frame).</summary>
    public IEnumerable<byte[]> Flush()
    {
        var outputs = new List<byte[]>();
        while (_nextCentre < _received)
            outputs.Add(Emit(lastKnown: _received - 1));
        _window.Clear();
        return outputs;
    }

    /// <summary>Gives a returned output buffer back for reuse (optional; avoids allocations on long clips).</summary>
    public void Recycle(byte[] buffer)
    {
        if (buffer.Length == _c.FrameBytes && _spare.Count < _c.Samples + 2)
            _spare.Enqueue(buffer);
    }

    byte[] Emit(long lastKnown)
    {
        long centre = _nextCentre;
        _nextCentre += _c.Decimation;
        var centreFrame = _window.First(f => f.Index == centre);
        // The frames of the window that exist and are in the centre frame's shot, with their weights.
        var parts = new List<(byte[] Data, int Weight)>();
        long total = 0;
        for (int k = 0; k < _c.Samples; k++)
        {
            long idx = centre - _before + k;
            if (idx < 0 || idx > lastKnown)
                continue;
            var f = _window.FirstOrDefault(x => x.Index == idx);
            if (f.Data == null || f.Shot != centreFrame.Shot)
                continue;
            parts.Add((f.Data, _fixedWeights[k]));
            total += _fixedWeights[k];
        }
        var output = _spare.Count > 0 ? _spare.Dequeue() : new byte[_c.FrameBytes];
        if (parts.Count == 1 || total == 0)
            centreFrame.Data.CopyTo(output, 0);
        else
            Accumulate(parts, total, output);
        FramesOut++;
        return output;
    }

    /// <summary>output = Σ wᵢ·frameᵢ / Σ wᵢ, rounded, over every byte (all three planes), in parallel stripes.</summary>
    static void Accumulate(List<(byte[] Data, int Weight)> parts, long total, byte[] output)
    {
        int n = output.Length;
        // weights renormalised to 16.16 so the sum is exactly 65536
        int[] w = new int[parts.Count];
        int acc = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            w[i] = (int)(parts[i].Weight * 65536L / total);
            acc += w[i];
        }
        w[0] += 65536 - acc;
        int stripes = Math.Max(1, Math.Min(Environment.ProcessorCount, n / 65536));
        int stripe = (n + stripes - 1) / stripes;
        Parallel.For(0, stripes, s =>
        {
            int start = s * stripe, end = Math.Min(n, start + stripe);
            for (int p = start; p < end; p++)
            {
                int sum = 32768; // rounding
                for (int i = 0; i < w.Length; i++)
                    sum += parts[i].Data[p] * w[i];
                output[p] = (byte)(sum >> 16);
            }
        });
    }

    void Trim()
    {
        long keepFrom = _nextCentre - _before;
        for (int i = _window.Count - 1; i >= 0; i--)
        {
            if (_window[i].Index < keepFrom)
            {
                if (_spare.Count < _c.Samples + 2)
                    _spare.Enqueue(_window[i].Data);
                _window.RemoveAt(i);
            }
        }
    }

    /// <summary>A sparse luma sample (every 4th pixel of every 4th row) for cheap scene-change detection.</summary>
    byte[] LumaSample(ReadOnlySpan<byte> frame)
    {
        int w = _c.Width, h = _c.Height;
        var s = new byte[(w / 4) * (h / 4)];
        int k = 0;
        for (int y = 0; y + 3 < h; y += 4)
            for (int x = 0; x + 3 < w; x += 4)
                if (k < s.Length)
                    s[k++] = frame[y * w + x];
        return s;
    }

    /// <summary>Mean absolute difference of two samples, 0..1.</summary>
    public static double MeanAbsDiff(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        long sum = 0;
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
            sum += Math.Abs(a[i] - b[i]);
        return n == 0 ? 0 : sum / (255.0 * n);
    }
}
