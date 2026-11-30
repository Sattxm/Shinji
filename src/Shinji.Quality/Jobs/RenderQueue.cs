// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shinji.Quality.Jobs;

/// <summary>
/// The Production page's queue: jobs run one at a time in order; pending jobs can be reordered or removed; a running job
/// can be canceled; failed or canceled jobs can be retried. The queue is saved after every change (atomically), so a
/// crash or restart finds it again, with a job that was running marked Interrupted (retry to run it again).
/// </summary>
public sealed class RenderQueue : IDisposable
{
    readonly JobRunner _runner;
    readonly string? _statePath;
    readonly object _gate = new();
    readonly List<RenderJob> _jobs = [];
    readonly SemaphoreSlim _wake = new(0);
    CancellationTokenSource? _current;
    string? _currentId;
    Task? _loop;
    readonly CancellationTokenSource _stop = new();

    public event Action<RenderJob>? JobChanged;

    /// <summary>Raised when the queue is paused or resumed.</summary>
    public event Action<bool>? PausedChanged;

    /// <summary>
    /// Paused: the job running now finishes, the next one does not start until <see cref="Resume"/>. (An encode in progress
    /// is not frozen: FFmpeg has no portable way to pause, and a suspended encoder would hold the disk and memory.)
    /// </summary>
    public bool Paused { get; private set; }

    public void Pause()
    {
        Paused = true;
        PausedChanged?.Invoke(true);
    }

    public void Resume()
    {
        Paused = false;
        PausedChanged?.Invoke(false);
        _wake.Release();
    }

    public RenderQueue(JobRunner runner, string? statePath = null)
    {
        _runner = runner;
        _statePath = statePath;
        Load();
    }

    public IReadOnlyList<RenderJob> Jobs
    {
        get { lock (_gate) return [.. _jobs]; }
    }

    /// <summary>Freezes the request into a job at the end of the queue.</summary>
    public RenderJob Add(Planning.ExportRequest request)
    {
        var job = RenderJob.Create(request);
        lock (_gate)
            _jobs.Add(job);
        Changed(job);
        _wake.Release();
        return job;
    }

    /// <summary>Moves a pending job to a new position among the jobs (running and finished jobs stay where they are).</summary>
    public bool Move(string id, int newIndex)
    {
        lock (_gate)
        {
            int i = _jobs.FindIndex(j => j.Id == id);
            if (i < 0 || _jobs[i].State != JobState.Pending)
                return false;
            var job = _jobs[i];
            _jobs.RemoveAt(i);
            _jobs.Insert(Math.Clamp(newIndex, 0, _jobs.Count), job);
        }
        Save();
        return true;
    }

    /// <summary>Removes every finished job (completed, failed, canceled, interrupted): export history is cleared, files stay.</summary>
    public int ClearHistory()
    {
        int n;
        lock (_gate)
            n = _jobs.RemoveAll(j => j.State is JobState.Completed or JobState.Failed or JobState.Canceled or JobState.Interrupted);
        Save();
        return n;
    }

    /// <summary>Removes a job that is not running.</summary>
    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (id == _currentId)
                return false;
            if (_jobs.RemoveAll(j => j.Id == id) == 0)
                return false;
        }
        Save();
        return true;
    }

    /// <summary>Cancels a pending job, or stops the running one (its temporary files are removed; the source is untouched).</summary>
    public void Cancel(string id)
    {
        lock (_gate)
        {
            if (id == _currentId)
            {
                _current?.Cancel();
                return;
            }
            int i = _jobs.FindIndex(j => j.Id == id && j.State == JobState.Pending);
            if (i < 0)
                return;
            _jobs[i] = _jobs[i] with { State = JobState.Canceled, Error = "Canceled before it started." };
        }
        Changed(Find(id)!);
    }

    /// <summary>Puts a failed, canceled or interrupted job back in the queue with the same frozen settings.</summary>
    public bool Retry(string id)
    {
        RenderJob? job;
        lock (_gate)
        {
            int i = _jobs.FindIndex(j => j.Id == id && j.State is JobState.Failed or JobState.Canceled or JobState.Interrupted);
            if (i < 0)
                return false;
            job = _jobs[i] = _jobs[i] with { State = JobState.Pending, Error = null, ErrorKind = null, Outputs = [], Progress = null };
        }
        Changed(job);
        _wake.Release();
        return true;
    }

    public RenderJob? Find(string id)
    {
        lock (_gate)
            return _jobs.FirstOrDefault(j => j.Id == id);
    }

    /// <summary>Starts running pending jobs in the background, one at a time.</summary>
    public void Start() => _loop ??= Task.Run(Loop);

    /// <summary>Waits until no job is pending or running (for tests and the command line).</summary>
    public async Task DrainAsync(CancellationToken ct = default)
    {
        Start();
        while (true)
        {
            lock (_gate)
                if (_currentId == null && (Paused || !_jobs.Any(j => j.State == JobState.Pending)))
                    return;
            await Task.Delay(50, ct).ConfigureAwait(false);
        }
    }

    async Task Loop()
    {
        while (!_stop.IsCancellationRequested)
        {
            RenderJob? next;
            lock (_gate)
            {
                next = Paused ? null : _jobs.FirstOrDefault(j => j.State == JobState.Pending);
                if (next != null)
                {
                    _currentId = next.Id;
                    _current = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                }
            }
            if (next == null)
            {
                try
                {
                    await _wake.WaitAsync(_stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                continue;
            }
            string id = next.Id;
            var finished = await _runner.RunAsync(next, new SyncProgress(p => Update(id, j => j with { State = p.State, Progress = p }, save: false)), _current!.Token).ConfigureAwait(false);
            lock (_gate)
            {
                int i = _jobs.FindIndex(j => j.Id == id);
                if (i >= 0)
                    _jobs[i] = finished;
                _currentId = null;
                _current.Dispose();
                _current = null;
            }
            Changed(finished);
        }
    }

    void Update(string id, Func<RenderJob, RenderJob> change, bool save)
    {
        RenderJob? job;
        lock (_gate)
        {
            int i = _jobs.FindIndex(j => j.Id == id);
            if (i < 0)
                return;
            job = _jobs[i] = change(_jobs[i]);
        }
        if (save)
            Save();
        JobChanged?.Invoke(job);
    }

    void Changed(RenderJob job)
    {
        Save();
        JobChanged?.Invoke(job);
    }

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    void Save()
    {
        if (_statePath == null)
            return;
        string json;
        lock (_gate)
            json = JsonSerializer.Serialize(new QueueFile(1, _jobs), Json);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_statePath))!);
        string tmp = _statePath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _statePath, overwrite: true);
    }

    void Load()
    {
        if (_statePath == null || !File.Exists(_statePath))
            return;
        try
        {
            var file = JsonSerializer.Deserialize<QueueFile>(File.ReadAllText(_statePath), Json);
            if (file?.Jobs == null)
                return;
            foreach (var j in file.Jobs)
                // A job that was running when Shinji stopped did not finish: it is not resumed behind the user's back.
                _jobs.Add(j.State is JobState.Preparing or JobState.Processing or JobState.Encoding or JobState.Validating
                    ? j with { State = JobState.Interrupted, Error = "Shinji stopped while this job ran. Retry to run it again; the original footage is unchanged." }
                    : j);
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            // A damaged queue file is set aside, never silently lost.
            try { File.Move(_statePath, _statePath + ".damaged", overwrite: true); } catch (IOException) { }
        }
    }

    sealed record QueueFile(int Schema, List<RenderJob> Jobs);

    /// <summary>Reports on the calling thread (Progress&lt;T&gt; posts to a context, which a background loop does not have).</summary>
    sealed class SyncProgress(Action<JobProgress> report) : IProgress<JobProgress>
    {
        public void Report(JobProgress value) => report(value);
    }

    public void Dispose()
    {
        _stop.Cancel();
        lock (_gate)
            _current?.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(10)); } catch (AggregateException) { }
        _stop.Dispose();
        _wake.Dispose();
    }
}
