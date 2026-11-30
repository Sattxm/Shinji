// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shinji.Quality.Methods;

/// <summary>How far a method is trusted (spec §66). Only stable methods are offered by default.</summary>
public enum MethodStatus { StableLocal, PlatformTested, Experimental, NeedsVerification, Deprecated, Failed }

public enum MethodKind { Auto, Remux, Encode, Master }

/// <summary>What a pass-through (Turbo) method accepts without re-encoding the video.</summary>
public sealed record InputCompatibility
{
    public string[] VideoCodecs { get; init; } = [];
    public string[] PixelFormats { get; init; } = [];
    public double MaxFps { get; init; } = 60;
    public int MinSide { get; init; } = 360;
    public int MaxSide { get; init; } = 4096;
    public bool SdrOnly { get; init; } = true;
}

/// <summary>A method's tunable values. Unset values fall back to the planner's defaults.</summary>
public sealed record MethodParams
{
    public string Codec { get; init; } = "h264";
    public int Width { get; init; } = 1080;
    public int Height { get; init; } = 1920;
    public double FpsCap { get; init; } = 60;
    public double? Quality { get; init; }
    public int? AverageKbps { get; init; }
    public int? MaxKbps { get; init; }
    public string? Preset { get; init; }
    public bool DarkSceneBias { get; init; }
    public int AudioKbps { get; init; } = 192;
    public double KeyframeSeconds { get; init; } = 2;
    public int? MasterWidth { get; init; }
    public int? MasterHeight { get; init; }
    public double? MasterQuality { get; init; }
    public string? MasterPreset { get; init; }
}

/// <summary>One versioned preparation method (spec §66): what it does, how far it is trusted, and how to check it.</summary>
public sealed record QualityMethod
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required MethodStatus Status { get; init; }
    public required string Summary { get; init; }
    public required MethodKind Kind { get; init; }
    public string? Fallback { get; init; }
    public string? LastTested { get; init; }
    public string[] Sources { get; init; } = [];
    public InputCompatibility? Input { get; init; }
    public MethodParams Params { get; init; } = new();
    public string[] Validation { get; init; } = [];
    public string[] Limitations { get; init; } = [];

    public bool IsExperimental => Status is MethodStatus.Experimental or MethodStatus.NeedsVerification;
    public bool IsOffered => Status is not (MethodStatus.Deprecated or MethodStatus.Failed);
}

/// <summary>A technique that was investigated and deliberately not implemented, with the reason.</summary>
public sealed record RejectedMethod(string Id, string Origin, string Reason);

/// <summary>
/// The methods Shinji knows: the built-in, offline set (always present, the permanent fallback), optionally overlaid by
/// a newer verified configuration file. Configuration is data only: nothing in it is ever executed.
/// </summary>
public sealed class MethodCatalog
{
    public IReadOnlyList<QualityMethod> Methods { get; }
    public IReadOnlyList<RejectedMethod> Rejected { get; }

    MethodCatalog(IReadOnlyList<QualityMethod> methods, IReadOnlyList<RejectedMethod> rejected)
    {
        Methods = methods;
        Rejected = rejected;
    }

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(new KebabCasePolicy()) },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    static readonly Lazy<MethodCatalog> _builtIn = new(() =>
    {
        using var stream = typeof(MethodCatalog).Assembly.GetManifestResourceStream("Shinji.Quality.methods.json")
            ?? throw new InvalidOperationException("The built-in methods are missing from the engine.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    });

    /// <summary>The methods built into this version of Shinji (offline, always available).</summary>
    public static MethodCatalog BuiltIn => _builtIn.Value;

    public QualityMethod Get(string id) => Find(id) ?? throw new SqeException(SqeError.InvalidRequest, $"There is no quality method '{id}'.");

    public QualityMethod? Find(string id) => Methods.FirstOrDefault(m => m.Id == id);

    /// <summary>Methods shown by default: stable ones; experimental ones only in the Experimental Lab.</summary>
    public IEnumerable<QualityMethod> Offered(bool includeExperimental) =>
        Methods.Where(m => m.IsOffered && (includeExperimental || !m.IsExperimental));

    public static MethodCatalog Parse(string json)
    {
        var file = JsonSerializer.Deserialize<CatalogFile>(json, Json) ?? throw new SqeException(SqeError.InvalidRequest, "The methods file is empty.");
        if (file.Schema != 1)
            throw new SqeException(SqeError.InvalidRequest, $"The methods file uses schema {file.Schema}; this Shinji reads schema 1.");
        var ids = new HashSet<string>();
        foreach (var m in file.Methods)
        {
            if (!ids.Add(m.Id))
                throw new SqeException(SqeError.InvalidRequest, $"The methods file lists '{m.Id}' twice.");
            if (m.Kind == MethodKind.Remux && m.Input == null)
                throw new SqeException(SqeError.InvalidRequest, $"Pass-through method '{m.Id}' must say which inputs it accepts.");
        }
        foreach (var m in file.Methods)
            if (m.Fallback != null && !ids.Contains(m.Fallback))
                throw new SqeException(SqeError.InvalidRequest, $"Method '{m.Id}' falls back to unknown method '{m.Fallback}'.");
        if (!file.Methods.Any(m => m.Id == "safe60" && m.Fallback == null))
            throw new SqeException(SqeError.InvalidRequest, "The methods file must keep Safe 60 as the final offline fallback.");
        return new MethodCatalog(file.Methods, file.Rejected ?? []);
    }

    /// <summary>
    /// The built-in methods with a newer configuration laid over them. A file that does not parse or validate is
    /// ignored (the built-in set stays): an update can never leave Shinji without a working method.
    /// </summary>
    public static MethodCatalog WithOverride(string? overridePath, out string? problem)
    {
        problem = null;
        if (overridePath == null || !File.Exists(overridePath))
            return BuiltIn;
        try
        {
            var over = Parse(File.ReadAllText(overridePath));
            var merged = BuiltIn.Methods.ToDictionary(m => m.Id);
            foreach (var m in over.Methods)
                merged[m.Id] = m;
            return new MethodCatalog([.. merged.Values], over.Rejected.Count > 0 ? over.Rejected : BuiltIn.Rejected);
        }
        catch (Exception e) when (e is JsonException or SqeException or IOException)
        {
            problem = $"The methods update could not be used ({e.Message}); the built-in methods are used.";
            return BuiltIn;
        }
    }

    sealed record CatalogFile(int Schema, List<QualityMethod> Methods, List<RejectedMethod>? Rejected);

    sealed class KebabCasePolicy : JsonNamingPolicy
    {
        public override string ConvertName(string name) => JsonNamingPolicy.KebabCaseLower.ConvertName(name);
    }
}
