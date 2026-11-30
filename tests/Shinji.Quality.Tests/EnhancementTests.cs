// SPDX-License-Identifier: GPL-2.0-or-later
using Shinji.Quality.Ai;
using Shinji.Quality.Blur;
using Shinji.Quality.Jobs;
using Shinji.Quality.Metrics;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Validation;

namespace Shinji.Quality.Tests;

public class TemporalBlenderTests
{
    const int W = 16, H = 16;

    static byte[] Frame(byte y, byte uv = 128)
    {
        var f = new byte[W * H * 3 / 2];
        Array.Fill(f, y, 0, W * H);
        Array.Fill(f, uv, W * H, W * H / 2);
        return f;
    }

    static List<byte[]> Run(TemporalBlender b, IEnumerable<byte[]> frames)
    {
        var outs = new List<byte[]>();
        foreach (var f in frames)
            outs.AddRange(b.Push(f).Select(o => o.ToArray()));
        outs.AddRange(b.Flush().Select(o => o.ToArray()));
        return outs;
    }

    [Fact]
    public void Static_pixels_come_out_unchanged()
    {
        var outs = Run(new TemporalBlender(new BlendConfig(W, H, 1, 5, BlurWeighting.GaussianSymmetric)), Enumerable.Range(0, 8).Select(_ => Frame(77)));
        Assert.Equal(8, outs.Count);
        Assert.All(outs, o => Assert.All(o.Take(W * H), p => Assert.Equal(77, p)));
    }

    [Fact]
    public void Two_shots_are_never_mixed_when_cuts_are_protected()
    {
        var frames = Enumerable.Range(0, 10).Select(i => Frame(i < 5 ? (byte)40 : (byte)200)).ToList();
        var protectedBlender = new TemporalBlender(new BlendConfig(W, H, 1, 3, BlurWeighting.Equal, SceneCutThreshold: 0.12));
        var outs = Run(protectedBlender, frames);
        Assert.Equal(1, protectedBlender.CutsDetected);
        Assert.All(outs, o => Assert.True(o[0] is 40 or 200, $"luma {o[0]} mixes the two shots"));

        var unprotected = Run(new TemporalBlender(new BlendConfig(W, H, 1, 3, BlurWeighting.Equal, SceneCutThreshold: 0)), frames);
        Assert.Contains(unprotected, o => o[0] is > 40 and < 200); // without protection the cut smears
    }

    [Fact]
    public void Motion_is_averaged_over_the_shutter_window()
    {
        byte[] values = [0, 0, 60, 0, 0];
        var outs = Run(new TemporalBlender(new BlendConfig(W, H, 1, 3, BlurWeighting.Equal, SceneCutThreshold: 0.5)), values.Select(v => Frame(v)));
        Assert.Equal(20, outs[2][0]); // (0 + 60 + 0) / 3
        Assert.Equal(20, outs[1][0]); // (0 + 0 + 60) / 3
    }

    [Fact]
    public void Decimation_turns_two_source_frames_into_one()
    {
        var outs = Run(new TemporalBlender(new BlendConfig(W, H, 2, 2)), Enumerable.Range(0, 8).Select(i => Frame((byte)(i * 10))));
        Assert.Equal(4, outs.Count);
    }
}

[Collection("media")]
public class MotionBlurExportTests(MediaFixture fx)
{
    JobRunner Runner => new(fx.Tools, fx.Encoders);

    [Fact]
    public async Task A_144fps_clip_is_blurred_down_to_60_with_a_shutter()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Fps144, OutputPath = fx.OutPath("blur144.mp4"), MethodId = "safe60",
            MotionBlur = new MotionBlurOptions { ShutterAngle = 360 },
        }));
        Assert.True(job.State == JobState.Completed, job.Error);
        Assert.True(job.Outputs[0].Validation.Passed, string.Join("; ", job.Outputs[0].Validation.Failures.Select(f => f.Detail)));
        Assert.Contains(job.Outputs[0].Validation.Checks, c => c.Id == "fps" && c.Outcome == CheckOutcome.Pass);
        Assert.Contains(job.Explanation, l => l.StartsWith("Motion blur done", StringComparison.Ordinal));
    }

    [Fact]
    public async Task In_place_blur_changes_moving_pictures_and_stays_valid()
    {
        var plain = await Runner.RunAsync(RenderJob.Create(new ExportRequest { SourcePath = fx.Landscape60, OutputPath = fx.OutPath("noblur.mp4"), MethodId = "safe60" }));
        var blurred = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Landscape60, OutputPath = fx.OutPath("blur60.mp4"), MethodId = "safe60", MotionBlur = new MotionBlurOptions { InPlaceFrames = 3 },
        }));
        Assert.True(blurred.State == JobState.Completed, blurred.Error);
        Assert.True(blurred.Outputs[0].Validation.Passed);
        var cmp = await QualityMetrics.CompareAsync(plain.Outputs[0].Path, blurred.Outputs[0].Path, measureUniqueFps: false);
        Assert.InRange(cmp.Psnr.Value!.Value, 10, 45); // different pictures (blurred), same content
    }

    [Fact]
    public async Task A_hard_cut_is_detected_and_not_blended_across()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.SceneCut, OutputPath = fx.OutPath("blurcut.mp4"), MethodId = "safe60", MotionBlur = new MotionBlurOptions { InPlaceFrames = 5 },
        }));
        Assert.True(job.State == JobState.Completed, job.Error);
        string note = job.Explanation.Single(l => l.StartsWith("Motion blur done", StringComparison.Ordinal));
        Assert.Matches(@"\b[1-3] scene cut", note);
    }

    [Fact]
    public async Task Turbo_is_refused_when_motion_blur_is_on()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.VerticalMkvOpus, OutputPath = fx.OutPath("turboblur.mp4"), MethodId = "turbo", MotionBlur = new MotionBlurOptions(),
        }));
        Assert.Equal(JobState.Failed, job.State);
        Assert.Equal(SqeError.InvalidRequest, job.ErrorKind);
    }
}

/// <summary>Runs only where the RIFE runtime is installed (SHINJI_RIFE_EXE, or ai/rife beside the program); reported as skipped otherwise.</summary>
public sealed class RifeFactAttribute : FactAttribute
{
    public RifeFactAttribute()
    {
        if (RifeRuntime.Find() == null)
            Skip = "rife-ncnn-vulkan is not installed (set SHINJI_RIFE_EXE and SHINJI_RIFE_MODELS)";
    }
}

[Collection("media")]
public class RifeInterpolationTests(MediaFixture fx)
{
    JobRunner Runner => new(fx.Tools, fx.Encoders);

    [RifeFact]
    public async Task Rife_creates_real_in_between_frames_30_to_60()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Small30, OutputPath = fx.OutPath("rife60.mp4"), MethodId = "auto", InterpolateTo = new Rational(60, 1),
        }));
        Assert.True(job.State == JobState.Completed, job.Error);
        Assert.True(job.Outputs[0].Validation.Passed, string.Join("; ", job.Outputs[0].Validation.Failures.Select(f => f.Detail)));
        Assert.Equal("safe60", job.ResolvedMethod);
        Assert.Contains(job.Explanation, l => l.StartsWith("AI interpolation: RIFE", StringComparison.Ordinal));
        // Real interpolation: nearly every frame differs from the one before (repeated frames would give ~30).
        double unique = (await SourceAnalysis.MeasureUniqueFpsAsync(job.Outputs[0].Path, job.Outputs[0].Validation.Media!.DurationSeconds))!.Value;
        Assert.True(unique > 50, $"only {unique:0.#} unique fps");
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(job.Outputs[0].Path)!, ".shinji-work-*")); // image sequences cleaned up
    }

    [RifeFact]
    public async Task Rife_never_morphs_two_shots_into_each_other()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.SceneCutSmall, OutputPath = fx.OutPath("rifecut.mp4"), MethodId = "safe60", InterpolateTo = new Rational(60, 1),
        }));
        Assert.True(job.State == JobState.Completed, job.Error);
        Assert.Matches(@"[1-9]\d* in-between frame\(s\) at scene cuts were kept", job.Explanation.First(l => l.StartsWith("AI interpolation", StringComparison.Ordinal)));
    }

    [RifeFact]
    public async Task Genuine_motion_is_not_reinterpolated()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Landscape60, OutputPath = fx.OutPath("rife-noop.mp4"), MethodId = "safe60", InterpolateTo = new Rational(60, 1),
        }));
        Assert.Equal(JobState.Failed, job.State);
        Assert.Contains("real motion is kept", job.Error);
    }
}

/// <summary>Runs only where realesrgan-ncnn-vulkan and its models are installed; reported as skipped otherwise.</summary>
public sealed class RealEsrganFactAttribute : FactAttribute
{
    public RealEsrganFactAttribute()
    {
        if (RealEsrganRuntime.Find() == null)
            Skip = "realesrgan-ncnn-vulkan is not installed (set SHINJI_REALESRGAN_EXE and SHINJI_REALESRGAN_MODELS)";
    }
}

public class UpscaleChoiceTests
{
    static RealEsrganRuntime FakeRuntime()
    {
        string dir = Directory.CreateTempSubdirectory("shinji-esrgan-models").FullName;
        foreach (string m in new[] { "realesr-animevideov3-x2", "realesr-animevideov3-x3", "realesr-animevideov3-x4", "realesrgan-x4plus", "realesrgan-x4plus-anime" })
        {
            File.WriteAllText(Path.Combine(dir, m + ".param"), "");
            File.WriteAllText(Path.Combine(dir, m + ".bin"), "");
        }
        return new RealEsrganRuntime("realesrgan-ncnn-vulkan", dir);
    }

    [Theory]
    [InlineData(UpscaleQuality.Fast, UpscaleContent.Realistic, 1080, 540, "realesr-animevideov3-x2", 2, false)]
    [InlineData(UpscaleQuality.Balanced, UpscaleContent.Stylized, 1080, 360, "realesr-animevideov3-x3", 3, false)]
    [InlineData(UpscaleQuality.Balanced, UpscaleContent.Realistic, 1080, 720, "realesr-animevideov3-x2", 2, false)]
    [InlineData(UpscaleQuality.HighQuality, UpscaleContent.Realistic, 1080, 540, "realesrgan-x4plus", 4, false)]
    [InlineData(UpscaleQuality.HighQuality, UpscaleContent.Anime, 1080, 540, "realesrgan-x4plus-anime", 4, false)]
    [InlineData(UpscaleQuality.MaximumDetail, UpscaleContent.Realistic, 1080, 540, "realesrgan-x4plus", 4, true)]
    public void The_model_and_scale_follow_the_quality_content_and_target(UpscaleQuality q, UpscaleContent c, int target, int sourceShort, string model, int scale, bool tta)
    {
        var pick = RealEsrganWorker.Choose(new UpscaleOptions { Quality = q, Content = c, TargetShortSide = target }, sourceShort, FakeRuntime());
        Assert.Equal((model, scale, tta), (pick.Model, pick.Scale, pick.Tta));
    }

    [Fact]
    public void A_missing_model_is_reported_not_substituted()
    {
        var empty = new RealEsrganRuntime("x", Directory.CreateTempSubdirectory("shinji-esrgan-empty").FullName);
        var e = Assert.Throws<SqeException>(() => RealEsrganWorker.Choose(new UpscaleOptions(), 360, empty));
        Assert.Equal(SqeError.ToolMissing, e.Kind);
    }
}

[Collection("media")]
public class RealEsrganUpscaleTests(MediaFixture fx)
{
    JobRunner Runner => new(fx.Tools, fx.Encoders);

    [RealEsrganFact]
    public async Task Real_esrgan_upscales_every_frame_across_chunks_and_the_export_stays_valid()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Tiny2s, OutputPath = fx.OutPath("esrgan.mp4"), MethodId = "auto",
            Upscale = new UpscaleOptions { Quality = UpscaleQuality.Fast },
        }));
        Assert.True(job.State == JobState.Completed, job.Error);
        Assert.True(job.Outputs[0].Validation.Passed, string.Join("; ", job.Outputs[0].Validation.Failures.Select(f => f.Detail)));
        Assert.Equal("safe60", job.ResolvedMethod); // upscaling changes the picture: never Turbo
        string note = job.Explanation.Single(l => l.StartsWith("AI upscaling: Real-ESRGAN", StringComparison.Ordinal));
        Assert.Contains("160×90 → 320×180, 60 frames", note);
        var v = job.Outputs[0].Validation.Media!.Video!;
        Assert.Equal((320, 180), (v.Width, v.Height));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(job.Outputs[0].Path)!, ".shinji-work-*"));
    }

    [RealEsrganFact]
    public async Task Turbo_is_refused_when_upscaling()
    {
        var job = await Runner.RunAsync(RenderJob.Create(new ExportRequest
        {
            SourcePath = fx.Tiny2s, OutputPath = fx.OutPath("esrgan-turbo.mp4"), MethodId = "turbo", Upscale = new UpscaleOptions(),
        }));
        Assert.Equal(JobState.Failed, job.State);
        Assert.Equal(SqeError.InvalidRequest, job.ErrorKind);
    }
}

public class AiRuntimeTests
{
    [Fact]
    public void A_missing_vulkan_driver_is_explained()
    {
        var e = AiRuntime.LoadFailure("AI upscaling", unchecked((int)0xC0000135));
        Assert.NotNull(e);
        Assert.Contains("Vulkan", e!.Message);
        Assert.Null(AiRuntime.LoadFailure("AI upscaling", 1)); // an ordinary failure is reported by the worker itself
    }
}
