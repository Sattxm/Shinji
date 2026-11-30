// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Shinji.Quality;
using Shinji.Quality.Metrics;
using Shinji.Quality.Probe;
using Shinji.Quality.Tooling;

namespace Shinji.Ui;

/// <summary>One file slot of the Quality Checker, with its measured properties (never estimated).</summary>
public sealed class CheckerSlot : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Hint { get; init; }
    public string? Path { get; set { field = value; Raise(); Raise(nameof(Name)); Raise(nameof(HasFile)); } }
    public string Name => Path != null ? System.IO.Path.GetFileName(Path) : App.Text.Get(Key == "delivered" ? "checker.notVerified" : "checker.none");
    public bool HasFile => Path != null;
    public bool Busy { get; set { field = value; Raise(); } }
    public string? Error { get; set { field = value; Raise(); } }
    public ObservableCollection<SummaryField> Fields { get; } = [];
}

/// <summary>
/// The Quality Checker (spec §32, §68): the original recording, the enhanced master, the TikTok-ready export and a delivered
/// rendition the user obtained legitimately, each with verified properties, and objective comparisons between the files
/// present. A slot without a file says so ("Not verified" for the delivered rendition); nothing about TikTok's playback is
/// inferred from the uploaded file.
/// </summary>
public sealed class QualityCheckerViewModel : INotifyPropertyChanged
{
    readonly FfTools? _tools;
    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public IReadOnlyList<CheckerSlot> Slots { get; }
    public ObservableCollection<string> Comparisons { get; } = [];
    public bool Comparing { get; private set; }
    public string? Problem => _tools == null ? App.Text.Get("studio.noFfmpeg") : null;

    public QualityCheckerViewModel(FfTools? tools)
    {
        _tools = tools;
        Slots =
        [
            new CheckerSlot { Key = "original", Title = App.Text.Get("checker.original"), Hint = App.Text.Get("checker.originalHint") },
            new CheckerSlot { Key = "master", Title = App.Text.Get("checker.master"), Hint = App.Text.Get("checker.masterHint") },
            new CheckerSlot { Key = "export", Title = App.Text.Get("checker.export"), Hint = App.Text.Get("checker.exportHint") },
            new CheckerSlot { Key = "delivered", Title = App.Text.Get("checker.delivered"), Hint = App.Text.Get("checker.deliveredHint") },
        ];
    }

    static void OnUi(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) a(); else d.BeginInvoke(a);
    }

    ICommand? _choose, _clear, _compare;

    public ICommand ChooseCommand => _choose ??= new RelayCommand(p =>
    {
        if (p is not CheckerSlot slot)
            return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = $"{App.Text.Get("studio.videos")}|*.mp4;*.mkv;*.mov;*.webm;*.m4v", CheckFileExists = true };
        if (dialog.ShowDialog() == true)
            _ = LoadAsync(slot, dialog.FileName);
    }, _ => _tools != null);

    public ICommand ClearCommand => _clear ??= new RelayCommand(p =>
    {
        if (p is CheckerSlot slot)
        {
            slot.Path = null;
            slot.Fields.Clear();
            slot.Error = null;
        }
    }, p => p is CheckerSlot { HasFile: true });

    public ICommand CompareCommand => _compare ??= new RelayCommand(_ => _ = CompareAsync(), _ => !Comparing && Slots.Count(s => s.HasFile) >= 2);

    public async Task LoadAsync(CheckerSlot slot, string path)
    {
        slot.Path = path;
        slot.Busy = true;
        slot.Error = null;
        slot.Fields.Clear();
        try
        {
            var summary = await MediaSummary.ReadAsync(path, measureUniqueFrames: true, tools: _tools);
            OnUi(() =>
            {
                foreach (var f in summary.Fields)
                    slot.Fields.Add(f);
            });
        }
        catch (SqeException e)
        {
            OnUi(() => slot.Error = e.Message);
        }
        finally
        {
            OnUi(() =>
            {
                slot.Busy = false;
                CommandManager.InvalidateRequerySuggested();
            });
        }
    }

    /// <summary>Each present file against the original (or the export, for the delivered copy): PSNR, SSIM, VMAF when available.</summary>
    async Task CompareAsync()
    {
        Comparing = true;
        Raise(nameof(Comparing));
        Comparisons.Clear();
        var bySlot = Slots.Where(s => s.HasFile).ToDictionary(s => s.Key, s => s);
        var pairs = new List<(string Reference, string Candidate)>();
        foreach (string c in new[] { "master", "export", "delivered" })
            if (bySlot.ContainsKey("original") && bySlot.ContainsKey(c))
                pairs.Add(("original", c));
        if (bySlot.ContainsKey("export") && bySlot.ContainsKey("delivered"))
            pairs.Add(("export", "delivered"));
        if (pairs.Count == 0 && bySlot.Count >= 2)
            pairs.Add((bySlot.Keys.First(), bySlot.Keys.Skip(1).First()));
        foreach (var (reference, candidate) in pairs)
        {
            try
            {
                var r = await QualityMetrics.CompareAsync(bySlot[reference].Path!, bySlot[candidate].Path!, measureUniqueFps: false, tools: _tools);
                string line = string.Format(CultureInfo.CurrentCulture, App.Text.Get("checker.compareLine"), bySlot[candidate].Title, bySlot[reference].Title,
                    Show(r.Psnr, "0.##", " dB"), Show(r.Ssim, "0.####", ""), Show(r.Vmaf, "0.##", ""), r.Alignment);
                OnUi(() => Comparisons.Add(line));
            }
            catch (SqeException e)
            {
                OnUi(() => Comparisons.Add($"{bySlot[candidate].Title} / {bySlot[reference].Title}: {e.Message}"));
            }
        }
        OnUi(() =>
        {
            Comparisons.Add(App.Text.Get("checker.metricsNote"));
            Comparing = false;
            Raise(nameof(Comparing));
            CommandManager.InvalidateRequerySuggested();
        });
    }

    static string Show(Measurement m, string format, string unit) =>
        m.Value is { } v ? (double.IsPositiveInfinity(v) ? "∞" : v.ToString(format, CultureInfo.CurrentCulture)) + unit : App.Text.Get("checker.notMeasured") + $" ({m.Unavailable})";
}
