// SPDX-License-Identifier: GPL-2.0-or-later
// shinji-sqe: the Shinji Quality Engine from a terminal. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using System.Text.Json;
using Shinji.Quality;
using Shinji.Quality.Encoding;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Metrics;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;
using Shinji.Quality.Validation;

const string Usage = """
shinji-sqe — Shinji Quality Engine

  probe    <file> [--unique]                 analyse a source and print recommendations
  encoders                                   list encoders that actually start on this PC
  methods  [--lab]                           list quality methods (and rejected techniques)
  plan     <file> <out.mp4> [options]        show exactly what an export would do, without running it
  export   <file> <out.mp4> [options]        export, validate, then move into place
  validate <file.mp4>                        check an MP4 against TikTok delivery expectations
  compare  <reference> <candidate>           PSNR / SSIM / VMAF (when available) and unique fps

options: --method auto|turbo|safe60|studio|max|lab.*   --vertical 1080|1440|2160
         --fit fill|fit|blur   --focus-x 0..1   --trim START[:END]   --fps N   --blend
         --sharpen 0..1   --denoise   --track N   --encoder NAME   --cpu   --master PATH
         --blur [--shutter DEG] [--blur-frames N] [--no-cut-protection]   --interpolate FPS (RIFE)
""";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(Usage);
    return 0;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
var ct = cts.Token;

try
{
    var tools = FfTools.Require();
    switch (args[0])
    {
        case "probe":
        {
            var r = await SourceAnalysis.AnalyzeAsync(Arg(1), args.Contains("--unique"), ct, tools);
            PrintMedia(r.Media);
            if (r.Timing is { } t)
                Console.WriteLine($"timing     {t.MeasuredFps:0.###} fps measured, {(t.IsConstant ? "constant" : $"variable ({t.IrregularShare:P1} irregular gaps)")}" +
                                  (t.UniqueFps is { } u ? $", {u:0.##} unique fps" : ""));
            Console.WriteLine();
            foreach (var rec in r.Recommendations)
                Console.WriteLine($"[{rec.Kind}] {rec.Message}");
            return 0;
        }
        case "encoders":
            foreach (var s in await EncoderCatalog.DetectAsync(tools, ct))
                Console.WriteLine($"{(s.Works ? "works " : "  --  ")} {s.Encoder.Name,-12} {s.Encoder.DisplayName,-26} {(s.Works ? "" : s.Failure)}");
            return 0;
        case "methods":
        {
            var c = MethodCatalog.BuiltIn;
            foreach (var m in c.Offered(args.Contains("--lab")))
                Console.WriteLine($"{m.Id,-18} {m.Name,-24} v{m.Version,-6} {m.Status,-17} {m.Summary}");
            Console.WriteLine("\nInvestigated and deliberately not implemented:");
            foreach (var r in c.Rejected)
                Console.WriteLine($"  {r.Id}: {r.Reason}");
            return 0;
        }
        case "plan":
        case "export":
        {
            var req = BuildRequest();
            var encoders = await EncoderCatalog.DetectAsync(tools, ct);
            if (args[0] == "plan")
            {
                var src = await SourceAnalysis.AnalyzeAsync(req.SourcePath, false, ct, tools);
                var catalog = MethodCatalog.BuiltIn;
                string? master = catalog.Get(req.MethodId).Kind == MethodKind.Master ? req.MasterOutputPath ?? JobRunner.DefaultMasterPath(req.OutputPath) : null;
                var plan = Planner.Plan(req with { MasterOutputPath = master }, src, encoders, catalog, req.OutputPath, master);
                foreach (string line in plan.Explanation)
                    Console.WriteLine("• " + line);
                foreach (string w in plan.Warnings)
                    Console.WriteLine("! " + w);
                Console.WriteLine();
                foreach (var step in plan.Steps)
                    Console.WriteLine("ffmpeg " + string.Join(' ', step.Args.Select(Quote)));
                return 0;
            }
            var runner = new JobRunner(tools, encoders);
            var job = await runner.RunAsync(RenderJob.Create(req), new Progress<JobProgress>(p =>
                Console.Error.Write($"\r{p.Stage,-34} {p.Fraction,6:P1}  {p.ProcessingFps,6:0.#} fps  {p.Speed,5:0.##}x  ETA {(p.Remaining is { } r ? r.ToString(@"mm\:ss") : "--:--")}   ")), ct);
            Console.Error.WriteLine();
            foreach (string line in job.Explanation)
                Console.WriteLine("• " + line);
            foreach (string w in job.Warnings)
                Console.WriteLine("! " + w);
            if (job.State != JobState.Completed)
            {
                Console.WriteLine($"\n{job.State}: {job.Error}");
                return 1;
            }
            foreach (var o in job.Outputs)
            {
                Console.WriteLine($"\n{o.Role}: {o.Path} ({o.Bytes / 1048576.0:0.0} MB)");
                PrintChecks(o.Validation);
            }
            return 0;
        }
        case "validate":
        {
            var report = await OutputValidator.ValidateAsync(new OutputExpectation
            {
                WritePath = Arg(1), Role = "delivery", RequireBt709 = true, RequireCfr = true, RequireH264High = true, RequireAac48k = true, ExpectAudio = true,
            }, tools, ct);
            PrintChecks(report);
            return report.Passed ? 0 : 1;
        }
        case "compare":
        {
            var r = await QualityMetrics.CompareAsync(Arg(1), Arg(2), true, ct, tools);
            Console.WriteLine($"alignment  {r.Alignment}\nPSNR       {r.Psnr}\nSSIM       {r.Ssim}\nVMAF       {r.Vmaf}\nunique fps reference {r.ReferenceUniqueFps}, candidate {r.CandidateUniqueFps}");
            return 0;
        }
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (SqeException e)
{
    Console.Error.WriteLine($"{e.Kind}: {e.Message}");
    return 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Canceled.");
    return 130;
}

string Arg(int i) => args.Length > i && !args[i].StartsWith("--", StringComparison.Ordinal)
    ? args[i]
    : throw new SqeException(SqeError.InvalidRequest, "Missing argument.\n" + Usage);

string? Opt(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;

double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

ExportRequest BuildRequest()
{
    Composition? comp = null;
    if (Opt("--vertical") is { } v)
    {
        var mode = Opt("--fit") switch { "fit" => FitMode.Fit, "blur" => FitMode.BlurredBackground, _ => FitMode.Fill };
        comp = v switch { "1440" => Composition.Vertical1440(mode), "2160" => Composition.Vertical2160(mode), _ => Composition.Vertical1080(mode) };
        if (Opt("--focus-x") is { } fx)
            comp = comp with { FocusX = D(fx) };
    }
    TrimRange? trim = null;
    if (Opt("--trim") is { } t)
    {
        var parts = t.Split(':');
        trim = new TrimRange(D(parts[0]), parts.Length > 1 && parts[1].Length > 0 ? D(parts[1]) : null);
    }
    return new ExportRequest
    {
        SourcePath = Arg(1),
        OutputPath = Arg(2),
        MethodId = Opt("--method") ?? "auto",
        MasterOutputPath = Opt("--master"),
        Composition = comp,
        Trim = trim,
        TargetFps = Opt("--fps") is { } f ? Rational.FromDouble(D(f)) : null,
        HighFps = args.Contains("--blend") ? HighFpsHandling.Blend : HighFpsHandling.Drop,
        Sharpen = Opt("--sharpen") is { } s ? D(s) : 0,
        Denoise = args.Contains("--denoise"),
        AudioTrack = Opt("--track") is { } tr ? int.Parse(tr, CultureInfo.InvariantCulture) - 1 : 0,
        PreferredEncoder = Opt("--encoder"),
        PreferHardware = !args.Contains("--cpu"),
        MotionBlur = args.Contains("--blur")
            ? new Shinji.Quality.Blur.MotionBlurOptions
            {
                ShutterAngle = Opt("--shutter") is { } sh ? D(sh) : 180,
                InPlaceFrames = Opt("--blur-frames") is { } bf ? int.Parse(bf, CultureInfo.InvariantCulture) : 3,
                SceneCutProtection = !args.Contains("--no-cut-protection"),
            }
            : null,
        InterpolateTo = Opt("--interpolate") is { } ip ? Rational.FromDouble(D(ip)) : null,
    };
}

static string Quote(string a) => a.Contains(' ') || a.Contains('[') || a.Contains(';') || a.Contains('\'') ? $"\"{a}\"" : a;

static void PrintMedia(MediaInfo m)
{
    Console.WriteLine($"file       {m.Path}\nformat     {m.FormatName}, {m.DurationSeconds:0.###} s, {m.SizeBytes / 1048576.0:0.0} MB" +
                      (m.BitRate is { } br ? $", {br / 1e6:0.##} Mbit/s" : ""));
    if (m.Video is { } v)
        Console.WriteLine($"video      {v.Codec} {v.Profile} {v.DisplayWidth}×{v.DisplayHeight}{(v.Rotation != 0 ? $" (rotated {v.Rotation}°)" : "")} " +
                          $"{v.PixelFormat} {v.BitDepth}-bit, nominal {v.NominalFps.Display} / average {v.AverageFps.Display} fps, " +
                          $"colour {v.Color.Matrix ?? "untagged"}/{v.Color.Transfer ?? "-"}/{v.Color.Primaries ?? "-"} range {v.Color.Range ?? "-"}{(v.Color.IsHdr ? " HDR" : "")}");
    foreach (var a in m.Audio)
        Console.WriteLine($"audio      #{a.Index} {a.Codec} {a.Profile} {a.SampleRate} Hz {a.Channels} ch{(a.Title is { } t ? $" \"{t}\"" : "")}");
}

static void PrintChecks(ValidationReport r)
{
    foreach (var c in r.Checks)
        Console.WriteLine($"  {(c.Outcome == CheckOutcome.Pass ? "PASS" : c.Outcome == CheckOutcome.Warn ? "WARN" : "FAIL")}  {c.Id,-24} {c.Detail}");
}
