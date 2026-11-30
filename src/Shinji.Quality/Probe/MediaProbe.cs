// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
using System.Globalization;
using System.Text.Json;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Probe;

/// <summary>Reads a file's streams and format with ffprobe (JSON), into <see cref="MediaInfo"/>.</summary>
public static class MediaProbe
{
    public static async Task<MediaInfo> ProbeAsync(string path, CancellationToken ct = default, FfTools? tools = null)
    {
        tools ??= FfTools.Require();
        if (!File.Exists(path))
            throw new SqeException(SqeError.MissingInput, $"The file is not there any more: {path}");
        var result = await ToolRunner.RunAsync(tools.FFprobe,
            ["-v", "error", "-print_format", "json", "-show_format", "-show_streams", "--", path], ct).ConfigureAwait(false);
        if (!result.Ok)
            throw new SqeException(SqeError.CorruptInput,
                $"This file could not be read as a video ({Path.GetFileName(path)}). It may be damaged or still being written.\n{result.StdErrTail}");
        try
        {
            return Parse(path, result.StdOut);
        }
        catch (JsonException e)
        {
            throw new SqeException(SqeError.CorruptInput, $"ffprobe's description of {Path.GetFileName(path)} could not be read.", e);
        }
    }

    /// <summary>Parses ffprobe's JSON (public for tests with recorded output).</summary>
    public static MediaInfo Parse(string path, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var format = root.TryGetProperty("format", out var f) ? f : default;
        VideoStreamInfo? video = null;
        var audio = new List<AudioStreamInfo>();
        if (root.TryGetProperty("streams", out var streams))
        {
            foreach (var s in streams.EnumerateArray())
            {
                string type = Str(s, "codec_type") ?? "";
                if (type == "video" && video == null && !IsAttachedPicture(s))
                    video = ParseVideo(s);
                else if (type == "audio")
                    audio.Add(ParseAudio(s));
            }
        }
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (format.ValueKind == JsonValueKind.Object && format.TryGetProperty("tags", out var t))
            foreach (var p in t.EnumerateObject())
                tags[p.Name] = p.Value.ToString();
        double duration = Dbl(format, "duration") ?? video?.DurationSeconds ?? audio.FirstOrDefault()?.DurationSeconds ?? 0;
        long size = Lng(format, "size") ?? (File.Exists(path) ? new FileInfo(path).Length : 0);
        return new MediaInfo(path, Str(format, "format_name") ?? "", duration, size, Lng(format, "bit_rate"), video, audio, tags);
    }

    static bool IsAttachedPicture(JsonElement s) =>
        s.TryGetProperty("disposition", out var d) && d.TryGetProperty("attached_pic", out var a) && a.ValueKind == JsonValueKind.Number && a.GetInt32() == 1;

    static VideoStreamInfo ParseVideo(JsonElement s)
    {
        string? pix = Str(s, "pix_fmt");
        int bitDepth = Int(s, "bits_per_raw_sample") ?? (pix != null && (pix.Contains("10") || pix.StartsWith("p010", StringComparison.Ordinal)) ? 10 : pix != null && pix.Contains("12") ? 12 : 8);
        int rotation = 0;
        bool dolbyVision = false;
        if (s.TryGetProperty("side_data_list", out var side))
        {
            foreach (var sd in side.EnumerateArray())
            {
                if (sd.TryGetProperty("rotation", out var r) && r.ValueKind == JsonValueKind.Number)
                    rotation = NormalizeRotation((int)Math.Round(r.GetDouble()));
                if ((Str(sd, "side_data_type") ?? "").Contains("DOVI", StringComparison.OrdinalIgnoreCase))
                    dolbyVision = true;
            }
        }
        if (rotation == 0 && s.TryGetProperty("tags", out var tags) && Str(tags, "rotate") is { } rot && int.TryParse(rot, out int deg))
            rotation = NormalizeRotation(-deg); // the old tag is clockwise, side data counter-clockwise; only the axis matters here
        var color = new ColorInfo(Known(Str(s, "color_range")), Known(Str(s, "color_space")), Known(Str(s, "color_transfer")), Known(Str(s, "color_primaries")));
        return new VideoStreamInfo(
            Int(s, "index") ?? 0,
            Str(s, "codec_name") ?? "unknown",
            Str(s, "profile"),
            Int(s, "level"),
            Str(s, "codec_tag_string"),
            Int(s, "width") ?? 0,
            Int(s, "height") ?? 0,
            rotation,
            pix,
            bitDepth,
            Rational.Parse(Str(s, "r_frame_rate")),
            Rational.Parse(Str(s, "avg_frame_rate")),
            Lng(s, "nb_frames"),
            Dbl(s, "duration"),
            Lng(s, "bit_rate"),
            color,
            Known(Str(s, "field_order")),
            dolbyVision);
    }

    static AudioStreamInfo ParseAudio(JsonElement s)
    {
        string? title = null, language = null;
        if (s.TryGetProperty("tags", out var tags))
        {
            title = Str(tags, "title") ?? Str(tags, "handler_name");
            language = Str(tags, "language");
        }
        return new AudioStreamInfo(Int(s, "index") ?? 0, Str(s, "codec_name") ?? "unknown", Str(s, "profile"),
            Int(s, "sample_rate") ?? 0, Int(s, "channels") ?? 0, Str(s, "channel_layout"), Lng(s, "bit_rate"), Dbl(s, "duration"), title, language);
    }

    static int NormalizeRotation(int degrees) => ((degrees % 360) + 360) % 360;

    static string? Known(string? v) => v is null or "unknown" or "unspecified" or "reserved" ? null : v;

    static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString() : null;

    static int? Int(JsonElement e, string name) =>
        Str(e, name) is { } s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : null;

    static long? Lng(JsonElement e, string name) =>
        Str(e, name) is { } s && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l) ? l : null;

    static double? Dbl(JsonElement e, string name) =>
        Str(e, name) is { } s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : null;
}
