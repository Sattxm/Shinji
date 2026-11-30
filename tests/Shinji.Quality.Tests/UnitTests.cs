// SPDX-License-Identifier: GPL-2.0-or-later
using Shinji.Quality.Blur;
using Shinji.Quality.Encoding;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;

namespace Shinji.Quality.Tests;

public class RationalTests
{
    [Theory]
    [InlineData(59.94, 60000, 1001)]
    [InlineData(29.97, 30000, 1001)]
    [InlineData(23.976, 24000, 1001)]
    [InlineData(60.0, 60, 1)]
    [InlineData(144.0, 144, 1)]
    public void Ntsc_rates_become_exact_fractions(double fps, long num, long den) =>
        Assert.Equal(new Rational(num, den), Rational.FromDouble(fps));

    [Fact]
    public void Parses_ffprobe_fractions() => Assert.Equal(60000.0 / 1001, Rational.Parse("60000/1001").Value, 6);
}

public class CodecLevelTests
{
    [Theory]
    [InlineData(1080, 1920, 60, "4.2")]
    [InlineData(1080, 1920, 30, "4.0")]
    [InlineData(1440, 2560, 60, "5.1")]
    [InlineData(2160, 3840, 30, "5.1")]
    [InlineData(2160, 3840, 60, "5.2")]
    [InlineData(1080, 1920, 120, "5.1")]
    public void H264_level_is_the_lowest_that_holds_the_picture(int w, int h, double fps, string level) =>
        Assert.Equal(level, CodecLevels.H264(w, h, fps));
}

public class EncoderArgsTests
{
    static EncoderInfo E(string name) => EncoderCatalog.ByName(name)!;

    [Fact]
    public void X264_capped_crf_uses_crf_and_vbv_but_no_average_bitrate()
    {
        var a = EncoderArgs.Build(new VideoEncodeSettings { Encoder = E("libx264"), Rate = RateControl.ConstantQuality(18, 20000), Preset = "medium" }, 1080, 1920, 60);
        string s = string.Join(' ', a);
        Assert.Contains("-crf 18", s);
        Assert.Contains("-maxrate 20000k -bufsize 40000k", s);
        Assert.DoesNotContain("-b:v", s);
        Assert.Contains("-profile:v high -level:v 4.2", s);
        Assert.Contains("keyint=120", s);
    }

    [Fact]
    public void Nvenc_constant_quality_maps_to_cq_with_zero_target()
    {
        string s = string.Join(' ', EncoderArgs.Build(new VideoEncodeSettings { Encoder = E("h264_nvenc"), Rate = RateControl.ConstantQuality(18, 20000) }, 1080, 1920, 60));
        Assert.Contains("-rc vbr -cq 19 -b:v 0", s);
        Assert.DoesNotContain("-crf", s);
    }

    [Theory]
    [InlineData("h264_amf", "-rc qvbr")]
    [InlineData("h264_qsv", "-global_quality 20")]
    [InlineData("libx265", "-tag:v hvc1")]
    public void Each_family_gets_its_own_rate_control(string encoder, string expected) =>
        Assert.Contains(expected, string.Join(' ', EncoderArgs.Build(new VideoEncodeSettings { Encoder = E(encoder), Rate = RateControl.ConstantQuality(18, 20000) }, 1080, 1920, 60)));

    [Fact]
    public void A_rate_control_with_both_modes_is_refused() =>
        Assert.Throws<SqeException>(() => new RateControl { Quality = 18, AverageKbps = 10000 }.Validate());
}

public class BlurWeightTests
{
    [Theory]
    [InlineData(BlurWeighting.Equal, 5)]
    [InlineData(BlurWeighting.Pyramid, 7)]
    [InlineData(BlurWeighting.GaussianSymmetric, 9)]
    [InlineData(BlurWeighting.Vegas, 6)]
    public void Weights_sum_to_one(BlurWeighting kind, int n) => Assert.Equal(1.0, BlurWeights.For(kind, n).Sum(), 9);

    [Fact]
    public void Pyramid_and_gaussian_are_symmetric_and_peak_in_the_middle()
    {
        foreach (var w in new[] { BlurWeights.Pyramid(7), BlurWeights.GaussianSymmetric(7) })
        {
            for (int i = 0; i < 7; i++)
                Assert.Equal(w[i], w[6 - i], 9);
            Assert.True(w[3] > w[0]);
        }
    }

    [Theory]
    [InlineData(120, 60, 360, 2)]
    [InlineData(240, 60, 360, 4)]
    [InlineData(240, 60, 180, 2)]
    [InlineData(60, 60, 180, 1)]
    public void Shutter_angle_sets_the_samples(double src, double outFps, double angle, int expected) =>
        Assert.Equal(expected, BlurWeights.SamplesForShutter(src, outFps, angle));

    [Fact]
    public void Blend_reduction_averages_the_frames_each_output_frame_covers()
    {
        string f = FrameRateReduction.Blend(240, new Rational(60, 1));
        Assert.StartsWith("tmix=frames=4:weights='0.25 0.25 0.25 0.25'", f);
        Assert.EndsWith("fps=60", f);
    }
}

public class TimingMathTests
{
    [Fact]
    public void Constant_rate_is_detected_from_out_of_order_timestamps()
    {
        var pts = Enumerable.Range(0, 120).Select(i => i / 60.0).Reverse().ToList();
        var t = SourceAnalysis.FromTimestamps(pts);
        Assert.True(t.IsConstant);
        Assert.Equal(60, t.MeasuredFps, 1);
    }

    [Fact]
    public void Uneven_gaps_are_variable_frame_rate()
    {
        var pts = new List<double>();
        double t = 0;
        for (int i = 0; i < 100; i++) { pts.Add(t); t += i % 4 == 0 ? 2 / 60.0 : 1 / 60.0; }
        Assert.False(SourceAnalysis.FromTimestamps(pts).IsConstant);
    }
}

public class MethodCatalogTests
{
    [Fact]
    public void Built_in_methods_load_with_safe60_as_the_final_fallback()
    {
        var c = MethodCatalog.BuiltIn;
        Assert.Null(c.Get("safe60").Fallback);
        Assert.Equal(MethodKind.Remux, c.Get("turbo").Kind);
        Assert.Equal(MethodStatus.StableLocal, c.Get("studio").Status);
        Assert.All(c.Methods.Where(m => m.Fallback != null), m => Assert.NotNull(c.Find(m.Fallback!)));
    }

    [Fact]
    public void Experimental_methods_are_only_offered_in_the_lab()
    {
        var c = MethodCatalog.BuiltIn;
        Assert.DoesNotContain(c.Offered(false), m => m.IsExperimental);
        Assert.Contains(c.Offered(true), m => m.Id == "lab.hevc-1080p60");
    }

    [Fact]
    public void Rejected_deceptive_techniques_are_documented_not_implemented()
    {
        var c = MethodCatalog.BuiltIn;
        Assert.Contains(c.Rejected, r => r.Id == "container-timescale-rescale");
        Assert.Contains(c.Rejected, r => r.Id == "ghost-frames");
        Assert.Contains(c.Rejected, r => r.Id == "decoy-audio-track");
        Assert.All(c.Rejected, r => Assert.Null(c.Find(r.Id)));
    }

    [Fact]
    public void A_broken_override_keeps_the_built_in_methods()
    {
        string path = Path.GetTempFileName();
        File.WriteAllText(path, "{ not json");
        var c = MethodCatalog.WithOverride(path, out string? problem);
        Assert.Same(MethodCatalog.BuiltIn, c);
        Assert.NotNull(problem);
        File.Delete(path);
    }

    [Fact]
    public void An_override_without_the_offline_fallback_is_refused()
    {
        string json = """{ "schema": 1, "methods": [ { "id": "x", "name": "X", "version": "1", "status": "experimental", "summary": "s", "kind": "encode" } ] }""";
        Assert.Throws<SqeException>(() => MethodCatalog.Parse(json));
    }
}

public class ProgressParserTests
{
    [Fact]
    public void Reads_ffmpeg_progress_blocks_and_estimates_from_measured_throughput()
    {
        var p = new ProgressParser(expectedSeconds: 10, expectedFps: 60);
        foreach (string l in new[] { "frame=300", "fps=120.5", "out_time_us=5000000", "speed=2.0x", "progress=continue" })
            p.Feed(l);
        Assert.Equal(300, p.Frame);
        Assert.Equal(0.5, p.Fraction, 3);
        Assert.Equal(600, p.TotalFrames);
        Assert.Equal(2.5, p.Remaining(TimeSpan.FromSeconds(2.5))!.Value.TotalSeconds, 3); // 5 s done in 2.5 s → 5 s left at 2x
        p.Feed("progress=end");
        Assert.Equal(1, p.Fraction);
    }

    [Fact]
    public void No_estimate_before_there_is_something_to_measure() =>
        Assert.Null(new ProgressParser(10, 60).Remaining(TimeSpan.FromSeconds(0.5)));
}

public class PromotionTests
{
    [Fact]
    public void A_validated_file_never_replaces_an_existing_one()
    {
        string dir = Directory.CreateTempSubdirectory("shinji-promote").FullName;
        string final = Path.Combine(dir, "clip.mp4");
        File.WriteAllText(final, "existing");
        string temp = Path.Combine(dir, "clip.shinji-partial-1.mp4");
        File.WriteAllText(temp, "new");
        string placed = JobRunner.Promote(temp, final);
        Assert.Equal(Path.Combine(dir, "clip (2).mp4"), placed);
        Assert.Equal("existing", File.ReadAllText(final));
        Assert.False(File.Exists(temp));
        Directory.Delete(dir, true);
    }
}

public class CompositionTests
{
    static VideoStreamInfo V(int w, int h) => new(0, "h264", "High", 42, "avc1", w, h, 0, "yuv420p", 8, new(60, 1), new(60, 1), null, 2, null,
        new ColorInfo("tv", "bt709", "bt709", "bt709"), "progressive", false);

    [Fact]
    public void Fill_crops_around_the_focus_point()
    {
        string f = FilterGraph.Compose(Composition.Vertical1080() with { FocusX = 0.25 }, V(1920, 1080), 1080, 1920, out int w, out int h);
        Assert.Equal((1080, 1920), (w, h));
        Assert.Contains("force_original_aspect_ratio=increase", f);
        Assert.Contains("crop=1080:1920:(iw-1080)*0.25", f);
    }

    [Fact]
    public void No_composition_only_shrinks_and_keeps_orientation()
    {
        FilterGraph.Compose(null, V(1280, 720), 1080, 1920, out int w, out int h);
        Assert.Equal((1280, 720), (w, h)); // never upscaled
        FilterGraph.Compose(null, V(3840, 2160), 1080, 1920, out w, out h);
        Assert.Equal((1920, 1080), (w, h)); // landscape box for a landscape source
    }

    [Fact]
    public void Filter_paths_are_escaped_for_ffmpeg() =>
        Assert.Equal("C\\:/Looks/it'\\''s.cube", FilterGraph.EscapeFilterPath(@"C:\Looks\it's.cube"));
}
