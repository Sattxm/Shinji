// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Shinji.Quality;
using Shinji.Quality.Encoding;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Planning;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;
using Shinji.Quality.Validation;

namespace Shinji.Ui;

public sealed record MethodOption(string Id, string Name, string Summary, string Status, bool IsExperimental);

public sealed record ChoiceOption(string Label, string Value);

public sealed record CheckRow(string Outcome, string Id, string Detail);

/// <summary>
/// TikTok Studio (spec §30): pick a clip, see what Shinji measured and recommends, choose a method and framing, see
/// exactly what the export will do, export through the render queue, then use the official upload page. Everything shown
/// comes from the Shinji Quality Engine; nothing is simulated. The simplest path is Choose clip → Auto Quality → Export.
/// </summary>
public sealed class TikTokStudioViewModel : INotifyPropertyChanged, IDisposable
{
    public const string UploadUrl = "https://www.tiktok.com/upload";
    public const string StudioUrl = "https://www.tiktok.com/tiktokstudio";

    readonly ProductionService _production;
    readonly FfTools? _tools;
    IReadOnlyList<EncoderStatus>? _encoders;
    RenderQueue? _queue;
    SourceReport? _report;
    string? _jobId;
    CancellationTokenSource? _analysis;

    public event PropertyChangedEventHandler? PropertyChanged;

    public TikTokStudioViewModel(ProductionService production)
    {
        _production = production;
        _tools = production.Tools;
        production.JobChanged += job => OnUi(() => Follow(job));
        RefreshMethods();
        FramingOptions =
        [
            new(App.Text.Get("studio.framingVertical"), "fill"),
            new(App.Text.Get("studio.framingBlur"), "blur"),
            new(App.Text.Get("studio.framingFit"), "fit"),
            new(App.Text.Get("studio.framingOriginal"), "original"),
        ];
        SizeOptions = [new("1080 × 1920", "1080"), new("1440 × 2560", "1440"), new("2160 × 3840", "2160")];
        OutputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Shinji", "TikTok");
    }

    void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    void RaiseMany(params string[] names)
    {
        foreach (string n in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    static void OnUi(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess())
            a();
        else
            d.BeginInvoke(a);
    }

    // ------------------------------------------------------------------ engine state

    /// <summary>Why the engine cannot run here (FFmpeg not beside Shinji), or null when it can.</summary>
    public string? EngineProblem => _tools == null ? App.Text.Get("studio.noFfmpeg") : null;

    public bool EngineReady => _tools != null;

    // ------------------------------------------------------------------ source

    public string? SourcePath { get; private set; }
    public string SourceName => SourcePath is { } p ? Path.GetFileName(p) : App.Text.Get("studio.noClip");
    public bool HasSource => _report != null;
    public bool Analyzing { get; private set; }
    public ObservableCollection<string> SourceLines { get; } = [];
    public ObservableCollection<string> Recommendations { get; } = [];

    // ------------------------------------------------------------------ choices

    public ObservableCollection<MethodOption> Methods { get; } = [];
    public IReadOnlyList<ChoiceOption> FramingOptions { get; }
    public IReadOnlyList<ChoiceOption> SizeOptions { get; }

    public bool ShowLab
    {
        get;
        set
        {
            field = value;
            RefreshMethods();
            Raise();
        }
    }

    public string MethodId
    {
        get;
        set
        {
            field = value;
            RaiseMany(nameof(MethodId), nameof(SelectedMethod));
            Replan();
        }
    } = "auto";

    public MethodOption? SelectedMethod => Methods.FirstOrDefault(m => m.Id == MethodId);

    public string Framing
    {
        get;
        set
        {
            field = value;
            RaiseMany(nameof(Framing), nameof(IsFill));
            Replan();
        }
    } = "fill";

    public bool IsFill => Framing == "fill";

    public string OutputSize
    {
        get;
        set
        {
            field = value;
            Raise();
            Replan();
        }
    } = "1080";

    /// <summary>Fill: which part of a landscape picture stays (0 left … 1 right).</summary>
    public double FocusX
    {
        get;
        set
        {
            field = Math.Clamp(value, 0, 1);
            Raise();
            Replan();
        }
    } = 0.5;

    /// <summary>Frames above 60 fps are blended into natural motion blur instead of dropped.</summary>
    public bool BlendHighFps
    {
        get;
        set
        {
            field = value;
            Raise();
            Replan();
        }
    }

    public double Sharpen
    {
        get;
        set
        {
            field = Math.Clamp(value, 0, 1);
            Raise();
            Replan();
        }
    }

    public bool Denoise
    {
        get;
        set
        {
            field = value;
            Raise();
            Replan();
        }
    }

    public string OutputFolder
    {
        get;
        set
        {
            field = value;
            Raise();
        }
    }

    // ------------------------------------------------------------------ plan

    public ObservableCollection<string> PlanLines { get; } = [];
    public ObservableCollection<string> PlanWarnings { get; } = [];
    public string? PlanError { get; private set; }
    public string TargetSummary { get; private set; } = "";
    public string EstimatedSize { get; private set; } = "";
    public string MethodStatus { get; private set; } = "";

    /// <summary>RIFE interpolation is offered only where its runtime is installed beside Shinji (ai\rife); AI upscaling is not built yet.</summary>
    public bool RifeAvailable { get; } = Quality.Ai.RifeRuntime.Find() != null;

    /// <summary>Real-ESRGAN upscaling is offered only where its runtime and models are installed beside Shinji (ai\realesrgan).</summary>
    public bool EsrganAvailable { get; } = Quality.Ai.RealEsrganRuntime.Find() != null;

    public string AiStatus
    {
        get
        {
            var parts = new List<string>();
            if (EsrganAvailable)
                parts.Add(UpscaleQuality == "off" ? App.Text.Get("studio.aiEsrganReady") : App.Text.Get("studio.aiEsrganOn"));
            if (RifeAvailable)
                parts.Add(Interpolate60 ? App.Text.Get("studio.aiRifeOn") : App.Text.Get("studio.aiRifeReady"));
            return parts.Count > 0 ? string.Join(" · ", parts) : App.Text.Get("studio.aiNotYet");
        }
    }

    public IReadOnlyList<ChoiceOption> UpscaleQualityOptions { get; } =
    [
        new(App.Text.Get("studio.upscaleOff"), "off"), new(App.Text.Get("studio.upscaleFast"), "fast"), new(App.Text.Get("studio.upscaleBalanced"), "balanced"),
        new(App.Text.Get("studio.upscaleHigh"), "high"), new(App.Text.Get("studio.upscaleMax"), "max"),
    ];

    public IReadOnlyList<ChoiceOption> UpscaleContentOptions { get; } =
    [
        new(App.Text.Get("studio.contentRealistic"), "realistic"), new(App.Text.Get("studio.contentStylized"), "stylized"), new(App.Text.Get("studio.contentAnime"), "anime"),
    ];

    /// <summary>off (default: AI upscaling is never switched on by itself), fast, balanced, high, max.</summary>
    public string UpscaleQuality
    {
        get;
        set
        {
            field = EsrganAvailable ? value : "off";
            RaiseMany(nameof(UpscaleQuality), nameof(AiStatus), nameof(Upscaling));
            Replan();
        }
    } = "off";

    public bool Upscaling => UpscaleQuality != "off";

    /// <summary>The looks (spec §49): None first; game presets, then Shinji's optional creative looks. Never applied by itself.</summary>
    public IReadOnlyList<ChoiceOption> LookOptions { get; } =
        [new(App.Text.Get("studio.lookNone"), "none"), .. Quality.Grading.GradePresets.All.Select(p => new ChoiceOption(p.Label, p.Id))];

    public string Look
    {
        get;
        set
        {
            field = value;
            RaiseMany(nameof(Look), nameof(HasLook), nameof(LookPurpose));
            Replan();
        }
    } = "none";

    public bool HasLook => Look != "none";
    public string LookPurpose => Quality.Grading.GradePresets.Find(Look)?.Purpose ?? "";

    public double LookIntensity
    {
        get;
        set
        {
            field = Math.Clamp(value, 0, 1);
            Raise();
            Replan();
        }
    } = 1;

    public string UpscaleContent
    {
        get;
        set
        {
            field = value;
            Raise();
            Replan();
        }
    } = "realistic";

    public string MotionBlurStatus => MotionBlur ? App.Text.Get("studio.blurFast") : BlendHighFps ? App.Text.Get("studio.blurBlend") : App.Text.Get("studio.blurOff");

    /// <summary>Fast motion blur: real frames blended (never across cuts).</summary>
    public bool MotionBlur
    {
        get;
        set
        {
            field = value;
            Raise();
            Replan();
        }
    }

    /// <summary>RIFE to 60 fps (only offered with the runtime installed; refused for clips that already have 60).</summary>
    public bool Interpolate60
    {
        get;
        set
        {
            field = value && RifeAvailable;
            RaiseMany(nameof(Interpolate60), nameof(AiStatus));
            Replan();
        }
    }

    // ------------------------------------------------------------------ job

    public bool Exporting { get; private set; }
    public double Progress { get; private set; }
    public string Stage { get; private set; } = "";
    public string ProgressDetail { get; private set; } = "";
    public string? Error { get; private set; }
    public string? ResultPath { get; private set; }
    public bool HasResult => ResultPath != null;
    public ObservableCollection<CheckRow> Checks { get; } = [];
    public ObservableCollection<string> ResultLines { get; } = [];

    // ------------------------------------------------------------------ commands

    ICommand? _choose, _export, _cancel, _openVideo, _openFolder, _copyPath, _openUpload, _openStudio, _chooseFolder;

    public ICommand ChooseClipCommand => _choose ??= new RelayCommand(_ =>
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = $"{App.Text.Get("studio.videos")}|*.mp4;*.mkv;*.mov;*.webm;*.m4v;*.avi",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() == true)
            _ = LoadAsync(dialog.FileName);
    }, _ => EngineReady && !Exporting);

    public ICommand ChooseFolderCommand => _chooseFolder ??= new RelayCommand(_ =>
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = Directory.Exists(OutputFolder) ? OutputFolder : null };
        if (dialog.ShowDialog() == true)
            OutputFolder = dialog.FolderName;
    }, _ => !Exporting);

    public ICommand ExportCommand => _export ??= new RelayCommand(_ => Export(), _ => HasSource && PlanError == null && !Exporting);

    public ICommand CancelCommand => _cancel ??= new RelayCommand(_ =>
    {
        if (_jobId != null)
            _queue?.Cancel(_jobId);
    }, _ => Exporting);

    public ICommand OpenVideoCommand => _openVideo ??= new RelayCommand(_ => App.ShellPaths.Open(ResultPath!), _ => HasResult);
    public ICommand OpenFolderCommand => _openFolder ??= new RelayCommand(_ => App.ShellPaths.ShowInExplorer(ResultPath), _ => HasResult);
    public ICommand CopyPathCommand => _copyPath ??= new RelayCommand(_ => Clipboard.SetText(ResultPath!), _ => HasResult);

    /// <summary>The official browser upload (spec §67): Shinji opens the page; the user uploads and posts themselves.</summary>
    public ICommand OpenUploadCommand => _openUpload ??= new RelayCommand(_ => App.ShellPaths.Open(UploadUrl));
    public ICommand OpenStudioCommand => _openStudio ??= new RelayCommand(_ => App.ShellPaths.Open(StudioUrl));

    // ------------------------------------------------------------------ work

    void RefreshMethods()
    {
        string current = Methods.Count == 0 ? "auto" : MethodId;
        Methods.Clear();
        foreach (var m in MethodCatalog.BuiltIn.Offered(ShowLab))
            Methods.Add(new MethodOption(m.Id, m.Name, m.Summary, StatusText(m.Status), m.IsExperimental));
        if (Methods.All(m => m.Id != current))
            MethodId = "auto";
        else
            Raise(nameof(SelectedMethod));
    }

    static string StatusText(Quality.Methods.MethodStatus s) => App.Text.Get(s switch
    {
        Quality.Methods.MethodStatus.StableLocal => "studio.statusStable",
        Quality.Methods.MethodStatus.PlatformTested => "studio.statusPlatform",
        Quality.Methods.MethodStatus.Experimental => "studio.statusExperimental",
        Quality.Methods.MethodStatus.NeedsVerification => "studio.statusVerify",
        _ => "studio.statusDeprecated",
    });

    /// <summary>Opens a clip: measures it (timing and unique frames in the background) and plans the export.</summary>
    public async Task LoadAsync(string path)
    {
        if (_tools == null)
            return;
        _analysis?.Cancel();
        var cts = _analysis = new CancellationTokenSource();
        SourcePath = path;
        _report = null;
        Analyzing = true;
        Error = null;
        ResultPath = null;
        SourceLines.Clear();
        Recommendations.Clear();
        PlanLines.Clear();
        PlanWarnings.Clear();
        Checks.Clear();
        ResultLines.Clear();
        RaiseMany(nameof(SourcePath), nameof(SourceName), nameof(HasSource), nameof(Analyzing), nameof(Error), nameof(ResultPath), nameof(HasResult));
        try
        {
            _encoders ??= await _production.EncodersAsync();
            var report = await SourceAnalysis.AnalyzeAsync(path, measureUniqueFrames: true, cts.Token, _tools);
            OnUi(() =>
            {
                if (cts.IsCancellationRequested)
                    return;
                _report = report;
                foreach (string line in Describe(report))
                    SourceLines.Add(line);
                foreach (var r in report.Recommendations)
                    Recommendations.Add(r.Message);
                Analyzing = false;
                RaiseMany(nameof(HasSource), nameof(Analyzing));
                Replan();
            });
        }
        catch (OperationCanceledException) { }
        catch (SqeException e)
        {
            OnUi(() =>
            {
                Analyzing = false;
                Error = e.Message;
                RaiseMany(nameof(Analyzing), nameof(Error));
            });
        }
    }

    static IEnumerable<string> Describe(SourceReport r)
    {
        var m = r.Media;
        var inv = CultureInfo.CurrentCulture;
        if (m.Video is { } v)
        {
            double fps = r.Timing?.MeasuredFps ?? v.AverageFps.Value;
            yield return string.Format(inv, "{0}×{1} · {2:0.##} fps ({3}) · {4} {5}", v.DisplayWidth, v.DisplayHeight, fps,
                r.Timing is { IsConstant: false } ? App.Text.Get("studio.variable") : App.Text.Get("studio.constant"),
                v.Codec.ToUpperInvariant(), v.Profile);
            yield return string.Format(inv, "{0:0.##} s · {1:0.0} MB{2}", m.DurationSeconds, m.SizeBytes / 1048576.0,
                m.VideoBitRateOrOverall is { } br ? string.Format(inv, " · {0:0.#} Mbit/s", br / 1e6) : "");
            yield return App.Text.Get("studio.colour") + ": " + (v.Color.IsHdr ? (v.Color.IsHlg ? "HDR HLG" : "HDR PQ") : "SDR") + " · " +
                         (v.Color.Matrix ?? App.Text.Get("studio.untagged")) + " · " + (v.Color.IsFullRange ? App.Text.Get("studio.fullRange") : App.Text.Get("studio.limitedRange")) +
                         string.Format(inv, " · {0}-bit {1}", v.BitDepth, v.PixelFormat);
            if (r.Timing?.UniqueFps is { } u)
                yield return string.Format(inv, App.Text.Get("studio.uniqueFps"), u);
        }
        yield return m.Audio.Count == 0
            ? App.Text.Get("studio.noAudio")
            : string.Format(inv, App.Text.Get("studio.audioTracks"), m.Audio.Count, m.FirstAudio!.Codec.ToUpperInvariant(), m.FirstAudio.SampleRate);
    }

    ExportRequest BuildRequest(string output)
    {
        Composition? comp = null;
        if (Framing != "original")
        {
            var mode = Framing switch { "blur" => FitMode.BlurredBackground, "fit" => FitMode.Fit, _ => FitMode.Fill };
            comp = OutputSize switch
            {
                "1440" => Composition.Vertical1440(mode),
                "2160" => Composition.Vertical2160(mode),
                _ => Composition.Vertical1080(mode),
            } with { FocusX = FocusX };
        }
        ColorGrade? grade = null;
        double lookSharpen = 0;
        if (Quality.Grading.GradePresets.Find(Look) is { } preset)
            (grade, lookSharpen) = preset.At(LookIntensity);
        return new ExportRequest
        {
            Grade = grade,
            SourcePath = SourcePath!,
            OutputPath = output,
            MethodId = MethodId,
            Composition = comp,
            HighFps = BlendHighFps ? HighFpsHandling.Blend : HighFpsHandling.Drop,
            Sharpen = Sharpen > 0 ? Sharpen : lookSharpen, // the user's own sharpening wins over the look's suggestion
            Denoise = Denoise,
            MotionBlur = MotionBlur ? new Quality.Blur.MotionBlurOptions() : null,
            InterpolateTo = Interpolate60 ? new Rational(60, 1) : null,
            Upscale = Upscaling
                ? new Quality.Ai.UpscaleOptions
                {
                    Quality = UpscaleQuality switch { "fast" => Quality.Ai.UpscaleQuality.Fast, "high" => Quality.Ai.UpscaleQuality.HighQuality, "max" => Quality.Ai.UpscaleQuality.MaximumDetail, _ => Quality.Ai.UpscaleQuality.Balanced },
                    Content = UpscaleContent switch { "anime" => Quality.Ai.UpscaleContent.Anime, "stylized" => Quality.Ai.UpscaleContent.Stylized, _ => Quality.Ai.UpscaleContent.Realistic },
                }
                : null,
            MethodsOverridePath = Path.Combine(Settings.SettingsStore.AppDataDir, "methods-update.json"),
        };
    }

    string OutputPathFor() => Path.Combine(OutputFolder, Path.GetFileNameWithoutExtension(SourcePath!) + " (TikTok).mp4");

    /// <summary>Plans again from the measured source (no FFmpeg run): shows exactly what an export would do and why.</summary>
    void Replan()
    {
        RaiseMany(nameof(MotionBlurStatus));
        if (_report == null || _encoders == null || SourcePath == null)
            return;
        PlanLines.Clear();
        PlanWarnings.Clear();
        PlanError = null;
        try
        {
            var req = BuildRequest(OutputPathFor());
            var catalog = MethodCatalog.WithOverride(req.MethodsOverridePath, out string? overrideProblem);
            if (req.Upscale != null)
            {
                // Real-ESRGAN runs first; the plan shown is the export that follows (from the upscaled frames).
                req = req with { Upscale = null, MethodId = catalog.Get(req.MethodId).Kind is MethodKind.Auto or MethodKind.Remux ? "safe60" : req.MethodId };
                PlanWarnings.Add(App.Text.Get("studio.esrganNote"));
            }
            if (req.InterpolateTo is { } to)
            {
                // RIFE runs first; the plan shown is the export that follows it (from the interpolated frames).
                if (to.Value <= Planner.SourceRate(_report).Value * 1.001)
                    throw new SqeException(SqeError.InvalidRequest, App.Text.Get("studio.alreadyFps"));
                req = req with { InterpolateTo = null, MethodId = catalog.Get(req.MethodId).Kind == MethodKind.Auto ? "safe60" : req.MethodId };
                PlanWarnings.Add(App.Text.Get("studio.rifeNote"));
            }
            string? master = catalog.Get(req.MethodId).Kind == MethodKind.Master ? JobRunner.DefaultMasterPath(req.OutputPath) : null;
            var plan = Planner.Plan(req with { MasterOutputPath = master }, _report, _encoders, catalog, req.OutputPath, master);
            if (Upscaling)
                PlanLines.Add(App.Text.Get("studio.esrganLine"));
            if (Interpolate60)
                PlanLines.Add(App.Text.Get("studio.rifeLine"));
            foreach (string l in plan.Explanation)
                PlanLines.Add(l);
            foreach (string w in plan.Warnings)
                PlanWarnings.Add(w);
            if (overrideProblem != null)
                PlanWarnings.Add(overrideProblem);
            TargetSummary = string.Format(CultureInfo.CurrentCulture, "{0}×{1} · {2} fps · {3}", plan.OutputWidth, plan.OutputHeight,
                plan.OutputFps?.Display ?? "?", plan.Encoder == "copy" ? App.Text.Get("studio.copyVideo") : plan.Encoder);
            EstimatedSize = plan.EstimatedBytes is { } b
                ? string.Format(CultureInfo.CurrentCulture, App.Text.Get("studio.estimate"), b / 1048576.0)
                : App.Text.Get("studio.estimateUnknown");
            MethodStatus = $"{plan.Method.Name} {plan.Method.Version} · {StatusText(plan.Method.Status)}";
        }
        catch (SqeException e)
        {
            PlanError = e.Message;
            TargetSummary = EstimatedSize = MethodStatus = "";
        }
        RaiseMany(nameof(PlanError), nameof(TargetSummary), nameof(EstimatedSize), nameof(MethodStatus));
    }

    async void Export()
    {
        if (_tools == null || _encoders == null || SourcePath == null)
            return;
        _queue ??= await _production.QueueAsync();
        if (_queue == null)
            return;
        Error = null;
        ResultPath = null;
        Checks.Clear();
        ResultLines.Clear();
        Exporting = true;
        Progress = 0;
        Stage = App.Text.Get("studio.queued");
        ProgressDetail = "";
        RaiseMany(nameof(Error), nameof(ResultPath), nameof(HasResult), nameof(Exporting), nameof(Progress), nameof(Stage), nameof(ProgressDetail));
        var job = _queue.Add(BuildRequest(OutputPathFor())); // frozen: later changes on the page do not touch this export
        _jobId = job.Id;
        _queue.Start();
    }

    void Follow(RenderJob job)
    {
        if (job.Id != _jobId)
            return;
        if (job.Progress is { } p && job.State is not (JobState.Completed or JobState.Failed or JobState.Canceled))
        {
            Progress = p.Fraction;
            Stage = p.Stage;
            ProgressDetail = string.Format(CultureInfo.CurrentCulture, "{0:P0} · {1:0.#} fps · {2:0.##}× · {3}", p.Fraction, p.ProcessingFps, p.Speed,
                p.Remaining is { } r ? string.Format(CultureInfo.CurrentCulture, App.Text.Get("studio.remaining"), r.ToString(@"m\:ss", CultureInfo.InvariantCulture)) : App.Text.Get("studio.measuring"));
        }
        switch (job.State)
        {
            case JobState.Completed:
                Exporting = false;
                Progress = 1;
                var delivery = job.Outputs.FirstOrDefault(o => o.Role == "delivery");
                ResultPath = delivery?.Path;
                Stage = App.Text.Get("studio.done");
                foreach (var o in job.Outputs)
                    ResultLines.Add(string.Format(CultureInfo.CurrentCulture, "{0}: {1} ({2:0.0} MB)", o.Role == "master" ? App.Text.Get("studio.master") : App.Text.Get("studio.delivery"),
                        Path.GetFileName(o.Path), o.Bytes / 1048576.0));
                if (delivery != null)
                    foreach (var c in delivery.Validation.Checks)
                        Checks.Add(new CheckRow(c.Outcome switch { CheckOutcome.Pass => "PASS", CheckOutcome.Warn => "WARN", _ => "FAIL" }, c.Id, c.Detail));
                break;
            case JobState.Failed:
            case JobState.Canceled:
            case JobState.Interrupted:
                Exporting = false;
                Error = job.Error;
                Stage = "";
                break;
        }
        RaiseMany(nameof(Exporting), nameof(Progress), nameof(Stage), nameof(ProgressDetail), nameof(Error), nameof(ResultPath), nameof(HasResult));
        CommandManager.InvalidateRequerySuggested();
    }

    public void Dispose()
    {
        _analysis?.Cancel(); // the queue belongs to ProductionService
    }
}
