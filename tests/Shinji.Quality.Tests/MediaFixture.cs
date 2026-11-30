// SPDX-License-Identifier: GPL-2.0-or-later
using Shinji.Quality.Encoding;
using Shinji.Quality.Tooling;

namespace Shinji.Quality.Tests;

/// <summary>
/// Synthetic test clips made with FFmpeg once per test run (lavfi test patterns and tones): every kind of source the
/// engine must handle, without shipping media files.
/// </summary>
public sealed class MediaFixture : IAsyncLifetime
{
    public FfTools Tools { get; } = FfTools.Require();
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "shinji-sqe-tests-" + Guid.NewGuid().ToString("N")[..8]);
    public IReadOnlyList<EncoderStatus> Encoders { get; private set; } = [];

    public string Landscape60 => P("landscape_1080p60_aac.mp4");
    public string VerticalMkvOpus => P("vertical_1080x1920_60_opus.mkv");
    public string HdrPq => P("hdr_pq_hevc10.mkv");
    public string Vfr => P("vfr.mp4");
    public string Fps144 => P("fps144.mp4");
    public string FullRange601 => P("fullrange_601.mp4");
    public string MultiAudio => P("multi_audio.mkv");
    public string Dup30In60 => P("dup30in60.mp4");
    public string Source1440 => P("source_2560x1440_60.mp4");
    public string NotFastStart => P("not_faststart.mp4");
    public string Corrupt => P("corrupt.mp4");
    public string Long => P("long_1080p60.mp4");
    public string SceneCut => P("scene_cut.mp4");
    public string Small30 => P("small_30.mp4");
    public string SceneCutSmall => P("scene_cut_small.mp4");
    public string Tiny2s => P("tiny_2s.mp4");

    string P(string name) => Path.Combine(Dir, name);

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Dir);
        Encoders = await EncoderCatalog.DetectAsync(Tools);
        var jobs = new List<Task>
        {
            Make(Landscape60, "-f", "lavfi", "-i", "testsrc2=size=1920x1080:rate=60:duration=2", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=2",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                "-color_range", "tv", "-c:a", "aac", "-b:a", "192k", "-ac", "2", "-shortest", "-movflags", "+faststart"),
            Make(VerticalMkvOpus, "-f", "lavfi", "-i", "testsrc2=size=1080x1920:rate=60:duration=2", "-f", "lavfi", "-i", "sine=f=330:r=48000:d=2",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                "-color_range", "tv", "-c:a", "libopus", "-b:a", "128k", "-shortest"),
            Make(HdrPq, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30:duration=2", "-c:v", "libx265", "-preset", "ultrafast", "-pix_fmt", "yuv420p10le",
                "-x265-params", "log-level=error:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc",
                "-colorspace", "bt2020nc", "-color_primaries", "bt2020", "-color_trc", "smpte2084", "-color_range", "tv"),
            // drops one frame in five: gaps of 1/60 and 2/60 (variable frame rate)
            Make(Vfr, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=60:duration=2", "-vf", "select='not(eq(mod(n\\,5)\\,1))'", "-fps_mode", "vfr",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p"),
            Make(Fps144, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=144:duration=2", "-f", "lavfi", "-i", "sine=f=500:r=48000:d=2",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest"),
            Make(FullRange601, "-f", "lavfi", "-i", "testsrc2=size=640x480:rate=30:duration=2", "-vf", "scale=out_range=pc:out_color_matrix=bt601,format=yuvj420p",
                "-c:v", "libx264", "-preset", "veryfast", "-colorspace", "bt470bg", "-color_range", "pc"),
            Make(MultiAudio, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=60:duration=2", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=2",
                "-f", "lavfi", "-i", "sine=f=880:r=48000:d=2", "-map", "0:v", "-map", "1:a", "-map", "2:a", "-c:v", "libx264", "-preset", "veryfast",
                "-pix_fmt", "yuv420p", "-c:a", "aac", "-metadata:s:a:0", "title=Mix", "-metadata:s:a:1", "title=Microphone", "-shortest"),
            Make(Dup30In60, "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30:duration=2", "-vf", "fps=60", "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p"),
            Make(Source1440, "-f", "lavfi", "-i", "testsrc2=size=2560x1440:rate=60:duration=1", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=1",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest"),
            Make(NotFastStart, "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=30:duration=1", "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p"),
            Make(Long, "-f", "lavfi", "-i", "testsrc2=size=1920x1080:rate=60:duration=20", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=20",
                "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest"),
            // two different shots joined with a hard cut
            Make(SceneCut, "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=30:duration=1", "-f", "lavfi", "-i", "mandelbrot=size=640x360:rate=30",
                "-filter_complex", "[1]trim=duration=1,setpts=PTS-STARTPTS[b];[0][b]concat=n=2:v=1:a=0,format=yuv420p", "-c:v", "libx264", "-preset", "veryfast"),
            Make(Small30, "-f", "lavfi", "-i", "testsrc2=size=320x180:rate=30:duration=0.5", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=0.5",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest"),
            Make(SceneCutSmall, "-f", "lavfi", "-i", "testsrc2=size=320x180:rate=30:duration=0.4", "-f", "lavfi", "-i", "mandelbrot=size=320x180:rate=30",
                "-filter_complex", "[1]trim=duration=0.4,setpts=PTS-STARTPTS[b];[0][b]concat=n=2:v=1:a=0,format=yuv420p", "-c:v", "libx264", "-preset", "veryfast"),
            // 60 frames: more than one Real-ESRGAN chunk (48)
            Make(Tiny2s, "-f", "lavfi", "-i", "testsrc2=size=160x90:rate=30:duration=2", "-f", "lavfi", "-i", "sine=f=440:r=48000:d=2",
                "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest"),
        };
        await Task.WhenAll(jobs);
        var bytes = new byte[256 * 1024];
        new Random(7).NextBytes(bytes);
        await File.WriteAllBytesAsync(Corrupt, bytes);
    }

    async Task Make(string path, params string[] args)
    {
        var all = new List<string> { "-hide_banner", "-v", "error", "-y" };
        all.AddRange(args);
        all.Add(path);
        var r = await ToolRunner.RunAsync(Tools.FFmpeg, all);
        if (!r.Ok)
            throw new InvalidOperationException($"Could not make {Path.GetFileName(path)}: {r.StdErrTail}");
    }

    public string OutPath(string name)
    {
        string d = Path.Combine(Dir, "out");
        Directory.CreateDirectory(d);
        return Path.Combine(d, name);
    }

    public Task DisposeAsync()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("SHINJI_KEEP_TEST_MEDIA") != "1")
                Directory.Delete(Dir, recursive: true);
        }
        catch (IOException) { }
        return Task.CompletedTask;
    }
}

[CollectionDefinition("media")]
public sealed class MediaCollection : ICollectionFixture<MediaFixture>;
