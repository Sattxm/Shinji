// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shinji.Quality.Bench;

/// <summary>When a delivered copy is looked at again (spec §70): right after processing, then 24 h, 72 h and 7 days.</summary>
public enum RetentionCheckpoint { Initial, After24h, After72h, After7d }

/// <summary>
/// What was seen at one checkpoint. Delivered values are null unless they were measured on a legitimately obtained copy;
/// a null is shown as "Not verified", never filled in from the uploaded file.
/// </summary>
public sealed record RetentionObservation
{
    public required RetentionCheckpoint Checkpoint { get; init; }
    public required DateTime ObservedAt { get; init; }
    public string? DeliveredResolution { get; init; }
    public double? DeliveredFps { get; init; }
    public double? DeliveredBitrateMbps { get; init; }
    /// <summary>How the delivered copy was obtained (other account's download, screen recording at native size...).</summary>
    public string? HowObtained { get; init; }
    public string? ViewingDevice { get; init; }
    /// <summary>The viewer's own judgement, 1 (bad) to 5 (indistinguishable from the export).</summary>
    public int? ObservedQuality { get; init; }
    public double? SsimVsExport { get; init; }
    public double? PsnrVsExport { get; init; }
    public string? Notes { get; init; }
}

/// <summary>One controlled test upload: what was uploaded, how, and what each checkpoint showed.</summary>
public sealed record RetentionTest
{
    public required string Id { get; init; }
    public required string MethodId { get; init; }
    public string? MethodVersion { get; init; }
    public required string ExportPath { get; init; }
    public string? SourceSummary { get; init; }
    public string? ExportSettings { get; init; }
    /// <summary>"browser upload", "TikTok Studio", "phone app"...</summary>
    public required string UploadRoute { get; init; }
    public required DateTime UploadedAt { get; init; }
    public string? PostUrl { get; init; }
    public List<RetentionObservation> Observations { get; init; } = [];
}

/// <summary>
/// The local record of retention tests (retention-tests.json, written atomically). Nothing here uploads or publishes:
/// the user uploads by hand and records what they saw (spec §70: never publish benchmark videos automatically).
/// </summary>
public sealed class RetentionLog(string path)
{
    public string Path { get; } = path;

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public List<RetentionTest> Load()
    {
        if (!File.Exists(Path))
            return [];
        return JsonSerializer.Deserialize<List<RetentionTest>>(File.ReadAllText(Path), Json) ?? [];
    }

    public void Save(List<RetentionTest> tests)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        string tmp = Path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(tests, Json));
        File.Move(tmp, Path, overwrite: true);
    }

    public RetentionTest Add(RetentionTest test)
    {
        var all = Load();
        all.Add(test);
        Save(all);
        return test;
    }

    public RetentionTest Record(string testId, RetentionObservation observation)
    {
        var all = Load();
        var t = all.FirstOrDefault(x => x.Id == testId) ?? throw new SqeException(SqeError.InvalidRequest, $"No retention test '{testId}'.");
        if (observation.ObservedQuality is < 1 or > 5)
            throw new SqeException(SqeError.InvalidRequest, "Observed quality is 1 to 5.");
        t.Observations.RemoveAll(o => o.Checkpoint == observation.Checkpoint);
        t.Observations.Add(observation);
        Save(all);
        return t;
    }

    /// <summary>When each checkpoint falls after the upload.</summary>
    public static TimeSpan Offset(RetentionCheckpoint c) => c switch
    {
        RetentionCheckpoint.Initial => TimeSpan.Zero,
        RetentionCheckpoint.After24h => TimeSpan.FromHours(24),
        RetentionCheckpoint.After72h => TimeSpan.FromHours(72),
        _ => TimeSpan.FromDays(7),
    };

    /// <summary>Checkpoints whose time has come and that have no observation yet.</summary>
    public static IReadOnlyList<RetentionCheckpoint> Due(RetentionTest t, DateTime now) =>
        Enum.GetValues<RetentionCheckpoint>()
            .Where(c => now >= t.UploadedAt + Offset(c) && t.Observations.All(o => o.Checkpoint != c))
            .ToList();
}
