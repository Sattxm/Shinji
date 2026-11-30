// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Text.Json;
using Shinji.Quality.Planning;

namespace Shinji.Quality.Grading;

/// <summary>One look (spec §49): its exact values are data, documented and reviewable, not a random filter mix.</summary>
public sealed record GradePreset
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Game { get; init; }
    public required string Purpose { get; init; }
    /// <summary>Recommended contrast-adaptive sharpening (0..1) after the final scale; 0 for none.</summary>
    public double Sharpen { get; init; }
    /// <summary>Shinji's creative looks: optional, never applied to gameplay automatically.</summary>
    public bool Creative { get; init; }
    public required ColorGrade Grade { get; init; }

    public string Label => $"{Game}: {Name}";

    /// <summary>The look at an intensity (0..1): the grade mixed with the original, sharpening scaled likewise.</summary>
    public (ColorGrade Grade, double Sharpen) At(double intensity)
    {
        double i = Math.Clamp(intensity, 0, 1);
        return (Grade with { Intensity = i }, Math.Round(Sharpen * i, 3));
    }
}

/// <summary>The built-in looks (Grading/presets.json, embedded). Users can save their own as the same JSON.</summary>
public static class GradePresets
{
    static readonly Lazy<IReadOnlyList<GradePreset>> _all = new(() =>
    {
        using var s = typeof(GradePresets).Assembly.GetManifestResourceStream("Shinji.Quality.presets.json")
            ?? throw new InvalidOperationException("The built-in looks are missing from the engine.");
        return Parse(new StreamReader(s).ReadToEnd());
    });

    public static IReadOnlyList<GradePreset> All => _all.Value;

    public static GradePreset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    public static IReadOnlyList<GradePreset> Parse(string json)
    {
        var file = JsonSerializer.Deserialize<PresetFile>(json, Json) ?? throw new SqeException(SqeError.InvalidRequest, "The looks file is empty.");
        foreach (var p in file.Presets)
            p.Grade.Validate();
        if (file.Presets.Select(p => p.Id).Distinct().Count() != file.Presets.Count)
            throw new SqeException(SqeError.InvalidRequest, "A look is listed twice.");
        return file.Presets;
    }

    sealed record PresetFile(int Schema, string? Note, List<GradePreset> Presets);
}
