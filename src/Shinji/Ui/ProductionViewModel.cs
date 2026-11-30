// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shinji.Quality.Jobs;
using Shinji.Quality.Methods;
using Shinji.Quality.Tooling;

namespace Shinji.Ui;

/// <summary>One job as the Production page shows it (its frozen settings never change; only its state does).</summary>
public sealed class JobRow : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public required string Id { get; init; }
    public required string FileName { get; init; }
    public required string SourcePath { get; init; }
    public string MethodName { get; set { field = value; Raise(); } } = "";
    public JobState State { get; set { field = value; Raise(); Raise(nameof(StateText)); Raise(nameof(IsPending)); Raise(nameof(IsRunning)); Raise(nameof(IsFinished)); Raise(nameof(CanRetry)); } }
    public string StateText => App.Text.Get("production.state." + State.ToString().ToLowerInvariant());
    public string Stage { get; set { field = value; Raise(); } } = "";
    public double Progress { get; set { field = value; Raise(); } }
    public string Detail { get; set { field = value; Raise(); } } = "";
    public string? Error { get; set { field = value; Raise(); } }
    public string? OutputPath { get; set { field = value; Raise(); Raise(nameof(HasOutput)); } }
    public ImageSource? Thumbnail { get; set { field = value; Raise(); } }
    public bool IsPending => State == JobState.Pending;
    public bool IsRunning => State is JobState.Preparing or JobState.Processing or JobState.Encoding or JobState.Validating;
    public bool IsFinished => State is JobState.Completed or JobState.Failed or JobState.Canceled or JobState.Interrupted;
    public bool CanRetry => State is JobState.Failed or JobState.Canceled or JobState.Interrupted;
    public bool HasOutput => OutputPath != null && File.Exists(OutputPath);
}

/// <summary>
/// The Production page (spec §31): the render queue and the export history, from the one shared queue. States, progress,
/// speed and remaining time are the engine's measurements; nothing is simulated.
/// </summary>
public sealed class ProductionViewModel : INotifyPropertyChanged
{
    readonly ProductionService _service;
    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public ObservableCollection<JobRow> Queue { get; } = [];
    public ObservableCollection<JobRow> History { get; } = [];
    public bool Paused { get; private set; }
    public bool Ready { get; private set; }
    public string? Problem { get; private set; }
    public bool QueueEmpty => Queue.Count == 0;
    public bool HistoryEmpty => History.Count == 0;

    public ProductionViewModel(ProductionService service)
    {
        _service = service;
        service.JobChanged += job => OnUi(() => Apply(job));
        service.PausedChanged += p => OnUi(() => { Paused = p; Raise(nameof(Paused)); });
        _ = LoadAsync();
    }

    static void OnUi(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) a(); else d.BeginInvoke(a);
    }

    async Task LoadAsync()
    {
        var q = await _service.QueueAsync();
        if (q == null)
        {
            Problem = App.Text.Get("studio.noFfmpeg");
            Raise(nameof(Problem));
            return;
        }
        OnUi(() =>
        {
            foreach (var j in q.Jobs)
                Apply(j);
            Paused = q.Paused;
            Ready = true;
            Raise(nameof(Paused));
            Raise(nameof(Ready));
        });
    }

    void Apply(RenderJob job)
    {
        var row = Queue.Concat(History).FirstOrDefault(r => r.Id == job.Id);
        if (row == null)
        {
            row = new JobRow { Id = job.Id, FileName = Path.GetFileName(job.Request.OutputPath), SourcePath = job.Request.SourcePath };
            _ = ThumbnailAsync(row);
        }
        row.MethodName = MethodCatalog.BuiltIn.Find(job.ResolvedMethod ?? job.Request.MethodId)?.Name ?? job.Request.MethodId;
        row.State = job.State;
        row.Error = job.Error;
        row.OutputPath = job.Outputs.FirstOrDefault(o => o.Role == "delivery")?.Path;
        if (job.Progress is { } p && row.IsRunning)
        {
            row.Stage = p.Stage;
            row.Progress = p.Fraction;
            row.Detail = string.Format(CultureInfo.CurrentCulture, "{0:P0} · {1:0.#} fps · {2} {3}", p.Fraction, p.ProcessingFps,
                App.Text.Get("production.elapsed") + " " + p.Elapsed.ToString(@"m\:ss", CultureInfo.InvariantCulture),
                p.Remaining is { } r ? "· " + string.Format(CultureInfo.CurrentCulture, App.Text.Get("studio.remaining"), r.ToString(@"m\:ss", CultureInfo.InvariantCulture)) : "");
        }
        else if (row.IsFinished)
        {
            row.Progress = job.State == JobState.Completed ? 1 : row.Progress;
            row.Stage = "";
            row.Detail = job.FinishedAt is { } f && job.StartedAt is { } s ? App.Text.Get("production.took") + " " + (f - s).ToString(@"m\:ss", CultureInfo.InvariantCulture) : "";
        }
        // Finished jobs live in the history, the others in the queue (one place each: spec §31).
        var (from, to) = row.IsFinished ? (Queue, History) : (History, Queue);
        if (from.Contains(row))
            from.Remove(row);
        if (!to.Contains(row))
        {
            if (to == History) to.Insert(0, row); else to.Add(row);
        }
        Raise(nameof(QueueEmpty));
        Raise(nameof(HistoryEmpty));
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>A small picture of the source (one frame, decoded once, cached on disk).</summary>
    async Task ThumbnailAsync(JobRow row)
    {
        if (_service.Tools is not { } tools || !File.Exists(row.SourcePath))
            return;
        string dir = Path.Combine(Settings.SettingsStore.AppDataDir, "thumbs");
        string file = Path.Combine(dir, row.Id + ".jpg");
        try
        {
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(dir);
                var r = await ToolRunner.RunAsync(tools.FFmpeg, ["-hide_banner", "-v", "error", "-ss", "0.5", "-i", row.SourcePath, "-frames:v", "1",
                    "-vf", "scale=192:-2", "-q:v", "4", "-y", file]);
                if (!r.Ok || !File.Exists(file))
                    return;
            }
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(file);
            image.EndInit();
            image.Freeze();
            OnUi(() => row.Thumbnail = image);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or Quality.SqeException) { }
    }

    ICommand? _cancel, _retry, _remove, _up, _down, _open, _show, _pause, _clear;
    public ICommand CancelCommand => _cancel ??= new RelayCommand(p => { if (p is JobRow r) _service.Queue?.Cancel(r.Id); }, p => p is JobRow { IsPending: true } or JobRow { IsRunning: true });
    public ICommand RetryCommand => _retry ??= new RelayCommand(p => { if (p is JobRow r) _service.Queue?.Retry(r.Id); }, p => p is JobRow { CanRetry: true });
    public ICommand RemoveCommand => _remove ??= new RelayCommand(p =>
    {
        if (p is JobRow r && _service.Queue?.Remove(r.Id) == true)
        {
            Queue.Remove(r);
            History.Remove(r);
            Raise(nameof(QueueEmpty));
            Raise(nameof(HistoryEmpty));
        }
    }, p => p is JobRow { IsRunning: false });
    public ICommand MoveUpCommand => _up ??= new RelayCommand(p => Move(p as JobRow, -1), p => p is JobRow { IsPending: true });
    public ICommand MoveDownCommand => _down ??= new RelayCommand(p => Move(p as JobRow, +1), p => p is JobRow { IsPending: true });
    public ICommand OpenOutputCommand => _open ??= new RelayCommand(p => { if (p is JobRow { OutputPath: { } o }) App.ShellPaths.Open(o); }, p => p is JobRow { HasOutput: true });
    public ICommand ShowInFolderCommand => _show ??= new RelayCommand(p => { if (p is JobRow { OutputPath: { } o }) App.ShellPaths.ShowInExplorer(o); }, p => p is JobRow { HasOutput: true });
    public ICommand PauseResumeCommand => _pause ??= new RelayCommand(_ => { if (_service.Queue is { } q) { if (q.Paused) q.Resume(); else q.Pause(); } }, _ => Ready);
    public ICommand ClearHistoryCommand => _clear ??= new RelayCommand(_ =>
    {
        _service.Queue?.ClearHistory();
        History.Clear();
        Raise(nameof(HistoryEmpty));
    }, _ => History.Count > 0);

    void Move(JobRow? row, int delta)
    {
        if (row == null || _service.Queue is not { } q)
            return;
        var jobs = q.Jobs.ToList();
        int at = jobs.FindIndex(j => j.Id == row.Id);
        if (at < 0 || !q.Move(row.Id, at + delta))
            return;
        int i = Queue.IndexOf(row), j = Math.Clamp(i + delta, 0, Queue.Count - 1);
        if (i >= 0 && i != j)
            Queue.Move(i, j);
    }
}
