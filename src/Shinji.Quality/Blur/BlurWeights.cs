// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
//
// Frame weighting curves for temporal motion blur. Independent implementation of the standard curves (equal, pyramid,
// symmetric Gaussian, "vegas") used by frame-blending tools such as f0e/blur (GPL-3.0, used as a reference for the
// behaviour only; no code copied).
namespace Shinji.Quality.Blur;

public enum BlurWeighting { Equal, Pyramid, GaussianSymmetric, Vegas }

public static class BlurWeights
{
    /// <summary>Weights for n frames, normalised to sum to 1.</summary>
    public static double[] For(BlurWeighting kind, int n, double gaussianSigma = 1.0) => kind switch
    {
        BlurWeighting.Equal => Equal(n),
        BlurWeighting.Pyramid => Pyramid(n),
        BlurWeighting.GaussianSymmetric => GaussianSymmetric(n, gaussianSigma),
        BlurWeighting.Vegas => Vegas(n),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static double[] Equal(int n)
    {
        Check(n);
        return Enumerable.Repeat(1.0 / n, n).ToArray();
    }

    /// <summary>Highest in the middle, falling linearly to the ends: a softer trail than equal weights.</summary>
    public static double[] Pyramid(int n)
    {
        Check(n);
        double half = (n - 1) / 2.0;
        return Normalize(Enumerable.Range(0, n).Select(i => half - Math.Abs(i - half) + 1).ToArray());
    }

    /// <summary>A Gaussian centred on the middle frame over [-2, 2]: the smoothest falloff, least ghosting at the ends.</summary>
    public static double[] GaussianSymmetric(int n, double sigma = 1.0)
    {
        Check(n);
        if (sigma <= 0)
            throw new ArgumentOutOfRangeException(nameof(sigma));
        if (n == 1)
            return [1.0];
        var w = new double[n];
        for (int i = 0; i < n; i++)
        {
            double x = -2 + 4.0 * i / (n - 1);
            w[i] = Math.Exp(-(x * x) / (2 * sigma * sigma));
        }
        return Normalize(w);
    }

    /// <summary>End frames at half weight (even counts), as some editors blend: avoids a hard edge at the trail's ends.</summary>
    public static double[] Vegas(int n)
    {
        Check(n);
        if (n % 2 == 1 || n < 2)
            return Equal(n);
        var w = new double[n];
        for (int i = 0; i < n; i++)
            w[i] = i == 0 || i == n - 1 ? 1 : 2;
        return Normalize(w);
    }

    /// <summary>
    /// How many of the frames between two output frames a shutter of this angle covers: 180° covers half the interval
    /// (the film look), 360° all of it. At least one frame.
    /// </summary>
    public static int SamplesForShutter(double sourceFps, double outputFps, double shutterAngleDegrees)
    {
        if (sourceFps <= 0 || outputFps <= 0 || shutterAngleDegrees <= 0 || shutterAngleDegrees > 360)
            throw new ArgumentOutOfRangeException(nameof(shutterAngleDegrees));
        double framesPerOutput = sourceFps / outputFps;
        return Math.Max(1, (int)Math.Round(framesPerOutput * shutterAngleDegrees / 360.0));
    }

    static double[] Normalize(double[] w)
    {
        double sum = w.Sum();
        return w.Select(x => x / sum).ToArray();
    }

    static void Check(int n)
    {
        if (n < 1 || n > 256)
            throw new ArgumentOutOfRangeException(nameof(n), "Between 1 and 256 frames can be blended.");
    }
}
