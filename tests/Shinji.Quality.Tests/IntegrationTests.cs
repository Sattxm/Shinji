// SPDX-License-Identifier: GPL-2.0-or-later
using System.Security.Cryptography;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Metrics;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Validation;

namespace Shinji.Quality.Tests;

[Collection("media")]
public class ProbeAndAnalysisTests(MediaFixture fx)
{
    [Fact]
    public async Task Probe_reads_codec_size_rate_audio_and_colour()
    {
        var m = await MediaProbe.ProbeAsync(fx.Landscape60);
        Assert.Equal("h264", m.Video!.Codec);
        Assert.Equal((1920, 1080), (m.Video.Width, m.Video.Height));
        Assert.Equal(60, m.Video.AverageFps.Value, 2);
        Assert.Equal("bt709", m.Video.Color.Matrix);
        Assert.True(m.FirstAudio!.IsAacLc);
        Assert.Equal(48000, m.FirstAudio.SampleRate);
    }

    [Fact]
    public async Task Hdr_and_ten_bit_are_detected()
    {
        var m = await MediaProbe.ProbeAsync(fx.HdrPq);
        Assert.True(m.Video!.Color.IsHdr);
        Assert.Equal(10, m.Video.BitDepth);
    }

    [Fact]
    public async Task Constant_and_variable_timing_are_told_apart()
    {
        Assert.True((await SourceAnalysis.MeasureTimingAsync(fx.Landscape60))!.IsConstant);
        Assert.False((await SourceAnalysis.MeasureTimingAsync(fx.Vfr))!.IsConstant);
    }

    [Fact]
    public async Task Duplicated_frames_show_the_real_unique_rate()
    {
        var r = await SourceAnalysis.AnalyzeAsync(fx.Dup30In60);
        Assert.InRange(r.Timing!.UniqueFps!.Value, 25, 35);
        Assert.True(r.Timing.HasManyDuplicates);
        Assert.Contains(r.Recommendations, x => x.Id == "duplicates");
    }

    [Fact]
    public async Task Recommendations_explain_hdr_high_fps_and_full_range()
    {
        Assert.Contains((await SourceAnalysis.AnalyzeAsync(fx.HdrPq, false)).Recommendations, r => r.Id == "hdr");
        Assert.Contains((await SourceAnalysis.AnalyzeAsync(fx.Fps144, false)).Recommendations, r => r.Id == "high-fps");
        Assert.Contains((await SourceAnalysis.AnalyzeAsync(fx.FullRange601, false)).Recommendations, r => r.Id == "full-range");
        Assert.Contains((await SourceAnalysis.AnalyzeAsync(fx.MultiAudio, false)).Recommendations, r => r.Id == "multi-audio");
    }

    [Fact]
    public async Task Corrupt_files_fail_with_a_clear_reason()
    {
        var e = await Assert.ThrowsAsync<SqeException>(() => MediaProbe.ProbeAsync(fx.Corrupt));
        Assert.Equal(SqeError.CorruptInput, e.Kind);
    }

    [Fact]
    public async Task Encoder_detection_only_reports_encoders_that_start()
    {
        Assert.Contains(fx.Encoders, s => s.Encoder.Name == "libx264" && s.Works);
        // No GPU in this test environment: hardware encoders built into FFmpeg must be reported as not working.
        Assert.All(fx.Encoders.Where(s => s.Encoder.IsHardware && s.Works), s => Assert.True(s.BuiltIn));
        await Task.CompletedTask;
    }
}

[Collection("media")]
public class PlannerTests(MediaFixture fx)
{
    async Task<ProcessingPlan> PlanFor(ExportRequest req)
    {
        var src = await SourceAnalysis.AnalyzeAsync(req.SourcePath, false);
        string? master = MethodCatalog.BuiltIn.Get(req.MethodId).Kind == MethodKind.Master ? fx.OutPath("m.mp4") : null;
        return Planner.Plan(req with { MasterOutputPath = master }, src, fx.Encoders, MethodCatalog.BuiltIn, req.OutputPath, master);
    }

    [Fact]
    public async Task Auto_keeps_compatible_video_untouched()
    {
        var p = await PlanFor(new ExportRequest { SourcePath = fx.VerticalMkvOpus, OutputPath = fx.OutPath("a.mp4") });
        Assert.Equal("turbo", p.Method.Id);
        Assert.False(p.ReencodesVideo);
        Assert.Contains(p.Steps[0].Args, a => a == "copy");
    }

    [Fact]
    public async Task Auto_reencodes_and_says_why_when_the_picture_changes()
    {
        var p = await PlanFor(new ExportRequest { SourcePath = fx.Landscape60, OutputPath = fx.OutPath("b.mp4"), Composition = Composition.Vertical1080() });
        Assert.Equal("safe60", p.Method.Id);
        Assert.True(p.ReencodesVideo);
        Assert.Contains(p.Explanation, l => l.Contains("framed to 1080×1920"));
    }

    [Fact]
    public async Task Turbo_refuses_to_silently_reencode()
    {
        var e = await Assert.ThrowsAsync<SqeException>(() => PlanFor(new ExportRequest
        {
            SourcePath = fx.Landscape60, OutputPath = fx.OutPath("c.mp4"), MethodId = "turbo", Grade = new ColorGrade { Saturation = 1.2 },
        }));
        Assert.Contains("colours are graded", e.Message);
    }

    [Fact]
    public async Task Hdr_cannot_pass_through_and_is_tone_mapped()
    {
        var p = await PlanFor(new ExportRequest { SourcePath = fx.HdrPq, OutputPath = fx.OutPath("d.mp4") });
        Assert.Equal("safe60", p.Method.Id);
        Assert.Contains("tonemap=tonemap=hable", string.Join(' ', p.Steps[0].Args));
    }

    [Fact]
    public async Task High_frame_rates_are_capped_with_real_frame_blending()
    {
        var p = await PlanFor(new ExportRequest { SourcePath = fx.Fps144, OutputPath = fx.OutPath("e.mp4"), MethodId = "safe60", HighFps = HighFpsHandling.Blend });
        Assert.Equal(60, p.OutputFps!.Value.Value, 3);
        Assert.Contains("tmix=frames=2", string.Join(' ', p.Steps[0].Args));
    }

    [Fact]
    public async Task Frames_are_never_repeated_to_raise_the_rate()
    {
        var e = await Assert.ThrowsAsync<SqeException>(() => PlanFor(new ExportRequest
        {
            SourcePath = fx.FullRange601, OutputPath = fx.OutPath("f.mp4"), MethodId = "safe60", TargetFps = new Rational(60, 1),
        }));
        Assert.Contains("does not repeat frames", e.Message);
    }

    [Fact]
    public async Task Maximum_quality_is_one_ffmpeg_run_with_two_outputs_and_no_plain_upscaled_master()
    {
        var p = await PlanFor(new ExportRequest { SourcePath = fx.Source1440, OutputPath = fx.OutPath("mx.mp4"), MethodId = "max", Composition = Composition.Vertical1080() });
        Assert.Single(p.Steps);
        Assert.Equal(2, p.Outputs.Count);
        Assert.Contains("split=2[vm][vd]", string.Join(' ', p.Steps[0].Args));
        // a 1080p source gets a 1080p master: no upscaling without AI
        var small = await PlanFor(new ExportRequest { SourcePath = fx.Landscape60, OutputPath = fx.OutPath("mx2.mp4"), MethodId = "max", Composition = Composition.Vertical1080() });
        Assert.Equal(1080, small.Outputs.Single(o => o.Role == "master").Width);
    }

    [Fact]
    public async Task The_source_can_never_be_the_output()
    {
        var e = await Assert.ThrowsAsync<SqeException>(() => PlanFor(new ExportRequest { SourcePath = fx.Landscape60, OutputPath = fx.Landscape60 }));
        Assert.Equal(SqeError.InvalidRequest, e.Kind);
    }
}

[Collection("media")]
public class ExportTests(MediaFixture fx)
{
    JobRunner Runner => new(fx.Tools, fx.Encoders);

    static string Sha(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s));
    }

    async Task<RenderJob> Run(ExportRequest req, CancellationToken ct = default)
    {
        var job = await Runner.RunAsync(RenderJob.Create(req), null, ct);
        return job;
    }

    static void AssertPassed(RenderJob job)
    {
        Assert.True(job.State == JobState.Completed, job.Error);
        Assert.All(job.Outputs, o => Assert.True(o.Validation.Passed, string.Join("; ", o.Validation.Failures.Select(f => f.Detail))));
    }

    [Fact]
    public async Task Turbo_copies_the_video_byte_for_byte_and_converts_only_the_audio()
    {
        string before = Sha(fx.VerticalMkvOpus);
        var job = await Run(new ExportRequest { SourcePath = fx.VerticalMkvOpus, OutputPath = fx.OutPath("turbo.mp4"), MethodId = "turbo" });
        AssertPassed(job);
        var checks = job.Outputs[0].Validation.Checks;
        Assert.Contains(checks, c => c.Id == "video-packets-identical" && c.Outcome == CheckOutcome.Pass);
        Assert.Contains(checks, c => c.Id == "faststart" && c.Outcome == CheckOutcome.Pass);
        Assert.True(job.Outputs[0].Validation.Media!.FirstAudio!.IsAacLc);
        Assert.Equal(before, Sha(fx.VerticalMkvOpus)); // the original is untouched
    }

    [Fact]
    public async Task Safe60_makes_a_valid_vertical_tiktok_file()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.Landscape60, OutputPath = fx.OutPath("safe60.mp4"), MethodId = "safe60", Composition = Composition.Vertical1080() });
        AssertPassed(job);
        var v = job.Outputs[0].Validation.Media!.Video!;
        Assert.Equal((1080, 1920), (v.Width, v.Height));
        Assert.Equal("High", v.Profile);
        Assert.Equal(42, v.Level);
        Assert.Equal("bt709", v.Color.Primaries);
        Assert.Contains(job.Outputs[0].Validation.Checks, c => c.Id == "cfr" && c.Outcome == CheckOutcome.Pass);
    }

    [Fact]
    public async Task Hdr_is_delivered_as_tagged_sdr()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.HdrPq, OutputPath = fx.OutPath("hdr.mp4"), MethodId = "safe60", Composition = Composition.Vertical1080(FitMode.BlurredBackground) });
        AssertPassed(job);
        var c = job.Outputs[0].Validation.Media!.Video!.Color;
        Assert.False(c.IsHdr);
        Assert.Equal("bt709", c.Transfer);
    }

    [Fact]
    public async Task A_144fps_recording_becomes_constant_60fps_with_blended_motion()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.Fps144, OutputPath = fx.OutPath("144.mp4"), MethodId = "safe60", HighFps = HighFpsHandling.Blend });
        AssertPassed(job);
        Assert.Contains(job.Outputs[0].Validation.Checks, c => c.Id == "fps" && c.Outcome == CheckOutcome.Pass);
    }

    [Fact]
    public async Task Variable_timing_becomes_constant()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.Vfr, OutputPath = fx.OutPath("vfr.mp4"), MethodId = "safe60" });
        AssertPassed(job);
        var timing = await SourceAnalysis.MeasureTimingAsync(job.Outputs[0].Path);
        Assert.True(timing!.IsConstant);
    }

    [Fact]
    public async Task Full_range_bt601_is_converted_and_tagged()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.FullRange601, OutputPath = fx.OutPath("601.mp4"), MethodId = "studio" });
        AssertPassed(job);
        var c = job.Outputs[0].Validation.Media!.Video!.Color;
        Assert.Equal("tv", c.Range);
        Assert.Equal("bt709", c.Matrix);
    }

    [Fact]
    public async Task A_chosen_audio_track_becomes_the_only_track()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.MultiAudio, OutputPath = fx.OutPath("track2.mp4"), MethodId = "safe60", AudioTrack = 1 });
        AssertPassed(job);
        Assert.Single(job.Outputs[0].Validation.Media!.Audio);
    }

    [Fact]
    public async Task Maximum_quality_writes_a_master_and_a_delivery_from_one_decode()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.Source1440, OutputPath = fx.OutPath("max.mp4"), MethodId = "max", Composition = Composition.Vertical1080() });
        AssertPassed(job);
        Assert.Equal(2, job.Outputs.Count);
        var master = job.Outputs.Single(o => o.Role == "master").Validation.Media!.Video!;
        var delivery = job.Outputs.Single(o => o.Role == "delivery").Validation.Media!.Video!;
        Assert.Equal((1440, 2560), (master.Width, master.Height));
        Assert.Equal((1080, 1920), (delivery.Width, delivery.Height));
    }

    [Fact]
    public async Task Canceling_leaves_no_partial_files_and_the_source_untouched()
    {
        string before = Sha(fx.Long);
        using var cts = new CancellationTokenSource();
        var task = Run(new ExportRequest { SourcePath = fx.Long, OutputPath = fx.OutPath("cancel.mp4"), MethodId = "studio", Composition = Composition.Vertical1080() }, cts.Token);
        await Task.Delay(1500);
        cts.Cancel();
        var job = await task;
        Assert.Equal(JobState.Canceled, job.State);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(fx.OutPath("x"))!, "cancel*"));
        Assert.Equal(before, Sha(fx.Long));
    }

    [Fact]
    public async Task A_corrupt_source_fails_honestly_and_writes_nothing()
    {
        var job = await Run(new ExportRequest { SourcePath = fx.Corrupt, OutputPath = fx.OutPath("corrupt-out.mp4") });
        Assert.Equal(JobState.Failed, job.State);
        Assert.Equal(SqeError.CorruptInput, job.ErrorKind);
        Assert.Contains("original footage is unchanged", job.Error);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(fx.OutPath("x"))!, "corrupt-out*"));
    }

    [Fact]
    public async Task The_validator_catches_a_file_without_fast_start()
    {
        var report = await OutputValidator.ValidateAsync(new OutputExpectation { WritePath = fx.NotFastStart, Role = "delivery" }, fx.Tools);
        Assert.Contains(report.Checks, c => c.Id == "faststart" && c.Outcome == CheckOutcome.Fail);
        Assert.False(report.Passed);
    }
}

[Collection("media")]
public class MetricsAndQueueTests(MediaFixture fx)
{
    [Fact]
    public async Task Identical_pictures_score_perfectly_and_vmaf_is_honest_about_availability()
    {
        var r = await QualityMetrics.CompareAsync(fx.Landscape60, fx.Landscape60, measureUniqueFps: false);
        Assert.True(double.IsPositiveInfinity(r.Psnr.Value!.Value) || r.Psnr.Value > 60);
        Assert.Equal(1.0, r.Ssim.Value!.Value, 3);
        Assert.True(r.Vmaf.Value != null || r.Vmaf.Unavailable != null);
    }

    [Fact]
    public async Task A_heavier_compression_scores_lower()
    {
        string bad = fx.OutPath("bad.mp4");
        await Tooling.ToolRunner.RunAsync(fx.Tools.FFmpeg, ["-hide_banner", "-v", "error", "-y", "-i", fx.Landscape60, "-c:v", "libx264", "-crf", "45", "-an", bad]);
        var r = await QualityMetrics.CompareAsync(fx.Landscape60, bad, measureUniqueFps: false);
        Assert.InRange(r.Psnr.Value!.Value, 5, 40);
        Assert.True(r.Ssim.Value < 0.99);
    }

    [Fact]
    public async Task The_queue_runs_jobs_in_order_and_survives_a_restart()
    {
        string state = fx.OutPath("queue.json");
        using (var q = new RenderQueue(new JobRunner(fx.Tools, fx.Encoders), state))
        {
            var a = q.Add(new ExportRequest { SourcePath = fx.VerticalMkvOpus, OutputPath = fx.OutPath("q1.mp4") });
            var b = q.Add(new ExportRequest { SourcePath = fx.FullRange601, OutputPath = fx.OutPath("q2.mp4") });
            await q.DrainAsync();
            Assert.All(q.Jobs, j => Assert.Equal(JobState.Completed, j.State));
            Assert.Equal("turbo", q.Find(a.Id)!.ResolvedMethod);
            Assert.Equal("safe60", q.Find(b.Id)!.ResolvedMethod);
        }
        // A job saved as running (Shinji stopped mid-render) comes back as Interrupted, never resumed silently.
        string json = File.ReadAllText(state).Replace("\"Completed\"", "\"Encoding\"");
        File.WriteAllText(state, json);
        using var reopened = new RenderQueue(new JobRunner(fx.Tools, fx.Encoders), state);
        Assert.All(reopened.Jobs, j => Assert.Equal(JobState.Interrupted, j.State));
        Assert.True(reopened.Retry(reopened.Jobs[0].Id));
    }
}

[Collection("media")]
public class ProductionEngineTests(MediaFixture fx)
{
    [Fact]
    public async Task A_paused_queue_finishes_nothing_until_resumed()
    {
        using var q = new RenderQueue(new JobRunner(fx.Tools, fx.Encoders));
        q.Pause();
        var job = q.Add(new ExportRequest { SourcePath = fx.VerticalMkvOpus, OutputPath = fx.OutPath("paused.mp4") });
        await q.DrainAsync(); // returns at once: paused
        Assert.Equal(JobState.Pending, q.Find(job.Id)!.State);
        q.Resume();
        await q.DrainAsync();
        Assert.Equal(JobState.Completed, q.Find(job.Id)!.State);
        Assert.Equal(1, q.ClearHistory());
        Assert.Empty(q.Jobs);
    }

    [Fact]
    public async Task The_summary_shows_measured_values_and_says_what_is_not_known()
    {
        var s = await MediaSummary.ReadAsync(fx.Landscape60, measureUniqueFrames: false);
        Assert.Equal("1920×1080", s["Resolution"]);
        Assert.StartsWith("60 fps, constant", s["Frame rate (measured)"]);
        Assert.Contains(s.Fields, f => f.Name == "Unique frames" && f.Value == null && f.Shown.StartsWith("Not measured"));
        var mkv = await MediaSummary.ReadAsync(fx.VerticalMkvOpus, measureUniqueFrames: false);
        Assert.Contains(mkv.Fields, f => f.Name == "Video bitrate" && f.Value == null); // MKV streams state no bitrate: not guessed
    }
}

[Collection("media")]
public class BenchmarkTests(MediaFixture fx)
{
    [Fact]
    public async Task A_benchmark_measures_every_candidate_and_stores_it()
    {
        string dir = fx.OutPath("bench");
        var store = new Bench.BenchmarkStore(Path.Combine(dir, "benchmarks.jsonl"));
        var results = await Bench.BenchmarkRunner.RunAsync(fx.Landscape60, dir,
            [new("Safe 60", "safe60", Composition.Vertical1080()), new("Lab: HEVC", "lab.hevc-1080p60", Composition.Vertical1080())],
            store, fx.Tools, fx.Encoders);
        Assert.All(results, r => Assert.True(r.Succeeded, r.Error));
        Assert.All(results, r => Assert.True(r.ValidationPassed));
        Assert.All(results, r => Assert.InRange(r.MeasuredFps!.Value, 59.9, 60.1));
        // Against the source framed the same way (lossless): good encodes of a test pattern score high.
        Assert.All(results, r => Assert.True(r.Psnr > 30 && r.Ssim > 0.9, $"{r.Candidate}: PSNR {r.Psnr}, SSIM {r.Ssim} vs {r.Reference}"));
        Assert.All(results, r => Assert.True(r.Vmaf != null || r.VmafUnavailable != null));
        var stored = store.ReadAll(out int damaged);
        Assert.Equal(2, stored.Count);
        Assert.Equal(0, damaged);
    }

    [Fact]
    public void A_damaged_database_line_is_skipped_not_fatal()
    {
        string path = Path.Combine(Directory.CreateTempSubdirectory("shinji-bench").FullName, "b.jsonl");
        File.WriteAllText(path, "{ broken\n");
        var store = new Bench.BenchmarkStore(path);
        store.Append(new Bench.BenchResult { Id = "x", Date = DateTime.UtcNow, Source = "s", SourceSummary = "s", Candidate = "c", MethodId = "safe60", Succeeded = true });
        Assert.Single(store.ReadAll(out int damaged));
        Assert.Equal(1, damaged);
    }

    [Fact]
    public void Retention_checkpoints_fall_due_in_order_and_unmeasured_values_stay_empty()
    {
        var log = new Bench.RetentionLog(Path.Combine(Directory.CreateTempSubdirectory("shinji-ret").FullName, "r.json"));
        var up = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        var t = log.Add(new Bench.RetentionTest { Id = "t1", MethodId = "safe60", ExportPath = "x.mp4", UploadRoute = "browser upload", UploadedAt = up });
        Assert.Equal([Bench.RetentionCheckpoint.Initial], Bench.RetentionLog.Due(t, up.AddHours(1)));
        log.Record("t1", new Bench.RetentionObservation { Checkpoint = Bench.RetentionCheckpoint.Initial, ObservedAt = up.AddHours(1), ObservedQuality = 4 });
        var reloaded = log.Load().Single();
        Assert.Null(reloaded.Observations.Single().DeliveredFps); // never filled in from the upload
        Assert.Equal([Bench.RetentionCheckpoint.After24h, Bench.RetentionCheckpoint.After72h], Bench.RetentionLog.Due(reloaded, up.AddHours(80)));
        Assert.Throws<SqeException>(() => log.Record("t1", new Bench.RetentionObservation { Checkpoint = Bench.RetentionCheckpoint.After24h, ObservedAt = up, ObservedQuality = 9 }));
    }
}

[Collection("media")]
public class GradePresetTests(MediaFixture fx)
{
    [Fact]
    public void Every_look_the_spec_names_exists_with_valid_values()
    {
        var names = Grading.GradePresets.All.Select(p => (p.Game, p.Name)).ToHashSet();
        foreach (var (game, name) in new[] { ("Dead by Daylight", "Clean Visibility"), ("Dead by Daylight", "Cinematic Fog"), ("Dead by Daylight", "Dark Cinematic"),
            ("Dead by Daylight", "Sharp Detail"), ("Dead by Daylight", "Natural Competitive"), ("Fortnite", "Vibrant Clean"), ("Fortnite", "Competitive"),
            ("Fortnite", "Cinematic"), ("Fortnite", "High Detail"), ("Rocket League", "Crisp Arena"), ("Rocket League", "Clean Motion"), ("Rocket League", "Vibrant Arena"),
            ("Call of Duty", "Clean Combat"), ("Call of Duty", "Cinematic"), ("Call of Duty", "Controlled Contrast"), ("Universal", "Natural Clean"),
            ("Universal", "Soft Cinematic"), ("Universal", "High Contrast"), ("Universal", "Neutral Detail") })
            Assert.Contains((game, name), names);
        Assert.Equal(5, Grading.GradePresets.All.Count(p => p.Creative));
        Assert.All(Grading.GradePresets.All, p => p.Grade.Validate());
    }

    [Fact]
    public void Intensity_zero_is_the_original_picture()
    {
        var (grade, sharpen) = Grading.GradePresets.Find("dbd-clean-visibility")!.At(0);
        Assert.True(grade.IsIdentity);
        Assert.Equal(0, sharpen);
        Assert.Null(FilterGraph.Grade(grade));
    }

    [Fact]
    public async Task Every_look_renders_with_ffmpeg_and_changes_the_picture()
    {
        string plain = fx.OutPath("look-plain.png");
        await Tooling.ToolRunner.RunAsync(fx.Tools.FFmpeg, ["-hide_banner", "-v", "error", "-y", "-i", fx.Landscape60, "-frames:v", "1", "-vf", "format=yuv420p", plain]);
        foreach (var preset in Grading.GradePresets.All)
        {
            var (grade, sharpen) = preset.At(0.8);
            string chain = FilterGraph.Grade(grade) ?? "null";
            if (sharpen > 0) chain += $",cas=strength={sharpen.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            string png = fx.OutPath($"look-{preset.Id}.png");
            var r = await Tooling.ToolRunner.RunAsync(fx.Tools.FFmpeg, ["-hide_banner", "-v", "error", "-y", "-i", fx.Landscape60, "-frames:v", "1",
                "-filter_complex", $"[0:v]{chain},format=yuv420p", png]);
            Assert.True(r.Ok, $"{preset.Id}: {r.StdErrTail}");
            var cmp = await Metrics.QualityMetrics.CompareAsync(plain, png, measureUniqueFps: false);
            Assert.True(cmp.Psnr.Value is { } p && !double.IsPositiveInfinity(p), $"{preset.Id} did not change the picture");
        }
    }
}
