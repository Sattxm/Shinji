# Architecture

Shinji is one native Windows desktop application built on Kairos 1.2.1's architecture (C#/.NET 10, WPF, libobs),
with the Shinji Quality Engine added as a separate, platform-independent library.

```
                ┌──────────────────────────────┐        named pipe (Ipc)        ┌──────────────────────────────┐
                │  Settings window process     │ ◄────────────────────────────► │  Engine process (tray)       │
                │  Shinji.exe --settings       │   status, caps, commands       │  Shinji.exe                  │
                │  WPF pages, editor, player   │                                │  libobs 32.2.2 (P/Invoke)    │
                │  TikTok Studio, Production   │                                │  capture, replay buffer,     │
                │  ── Shinji.Quality (SQE) ──  │                                │  encoders, audio, hotkeys,   │
                │  queue, planner, validator   │                                │  game detection, Smart Save  │
                └──────────────┬───────────────┘                                └──────────────────────────────┘
                               │ child processes (argument lists, never a shell)
                 ┌─────────────┼─────────────────────────────┐
                 ▼             ▼                             ▼
             ffprobe        ffmpeg (encode, validate,     AI workers (M4): realesrgan-ncnn-vulkan,
             (analysis)     hash, metrics)                rife-ncnn-vulkan
```

## Processes and isolation (spec §36)

- **Engine process** (inherited from Kairos): owns libobs, capture, the replay buffer, encoders and hotkeys. It keeps
  recording whatever the window does.
- **Settings window process** (`--settings`, inherited): all pages. SQE runs here as a library, but every heavy step
  is an **ffmpeg/ffprobe child process** at below-normal priority, so an encoder or filter crash ends only that child.
  This was exercised for real: FFmpeg 6.1 aborted with heap corruption on one filter combination during testing, and
  the job failed cleanly with the original untouched (KNOWN_LIMITATIONS.md).
- **AI workers** (milestone 4): the ncnn-vulkan executables, also child processes, so a GPU driver crash or out-of-memory
  cannot reach the recorder or the window.

## Shinji Quality Engine (`src/Shinji.Quality`, net10.0, no packages)

| Folder | Responsibility |
|---|---|
| `Tooling/` | Locates ffmpeg/ffprobe (SHINJI_FFMPEG_DIR, `ffmpeg\` beside the program, PATH); runs tools with `ArgumentList`, bounded output, cancellation that kills the process tree |
| `Probe/` | `MediaProbe` (ffprobe JSON → `MediaInfo`: codec, profile, level, size, rotation, pixel format, bit depth, rates, colour, HDR, Dolby Vision, audio tracks); `SourceAnalysis` (timing from packet PTS: CFR/VFR, measured fps; unique fps via `mpdecimate`; plain-language recommendations) |
| `Encoding/` | `EncoderCatalog` (built-in encoders + real test encode for hardware ones); `EncoderArgs` (one rate-control mode per family: x264/x265 CRF, NVENC CQ, AMF QVBR, QSV ICQ, SVT-AV1 CRF, optional VBV cap); `CodecLevels` (H.264 Table A-1) |
| `Methods/` | `MethodCatalog` (built-in `methods.json`, optional verified override laid over it, validation of fallbacks, rejected techniques) |
| `Planning/` | `ExportRequest` (frozen user choices), `FilterGraph` (stage order of §65), `Planner` (Auto/Turbo/encode/master decisions, exact arguments, explanation) |
| `Validation/` | `Mp4Boxes` (read-only top-level box reader), `OutputValidator` (every check before promotion), `StreamHashes` (packet and decoded SHA-256) |
| `Jobs/` | `RenderJob` (immutable snapshot), `ProgressParser` (ffmpeg `-progress`), `JobRunner` (analyse → plan → temp → validate → promote), `RenderQueue` (ordered, reorder/cancel/retry, persisted atomically, interrupted jobs never resumed silently) |
| `Metrics/` | PSNR, SSIM, VMAF (when libvmaf exists) after aligning size and rate; unique fps |
| `Blur/` | Weighting curves, shutter-angle sample counts; `TemporalBlender` (bounded window, fixed-point weights, scene-cut protection); `MotionBlurRunner` (decoder FFmpeg → raw yuv420p → blender → encoder FFmpeg) |
| `Ai/` | `RifeRuntime` (locate executable and models), `RifeWorker` (scene cuts via FFmpeg scene score, PNG sequence in a temp folder, rife-ncnn-vulkan, cut frames replaced by real frames, lossless x264 QP 0 intermediate) |

`src/Shinji.Quality.Cli` (`shinji-sqe`) exposes the same engine from a terminal. `tests/Shinji.Quality.Tests` runs it
against a real FFmpeg with synthetic clips.

### Processing order (spec §65)

Input probe → decode → de-interlace → colour normalisation (BT.709, HDR tone map) → constant timing → frame-rate
reduction (drop or blend) → denoise → composition (fill / fit / blurred background / manual crop) → grading (eq, LUT) →
sharpening (after the last scale) → pixel format → encode → MP4 (fast start) → validation → promotion.
Maximum Quality splits after grading: the master is encoded at its size, the delivery is downsampled from the same
frames, in one FFmpeg run (no intermediate lossy file).

### Data and files

- Sources are only read. Outputs are written as `<name>.shinji-partial-<job>.mp4` beside the destination, validated,
  then renamed (same volume). Existing files are never replaced.
- The queue is saved as JSON after every change (write to `.tmp`, then move). A job that was running when Shinji
  stopped comes back as **Interrupted**.

## Application layer (inherited, with Shinji changes)

- Branding: `AppInfo` (names, mutexes, pipes, Run key), `AppIconArt`/`TrayController` (mark drawn with GDI+),
  `Ui/Assets/wordmark-*.png`, `app.ico`.
- Theme: `Settings/ThemePalette.cs` seeds (Captain Purple default, Captain Gold, Obsidian) derive every `Theme.xaml`
  key; `ThemeChoice` maps the saved id.
- Home wallpaper: `Ui/HomeWallpaper.cs` (import, decode once, cache), shown in the Status page's stage only while
  nothing records.
- Updates: Velopack, but `AppInfo.ReleaseRepository` is empty, so no update is looked for until Shinji has signed
  releases of its own.

## Storage (independent of Kairos)

`%LOCALAPPDATA%\Shinji` (settings, logs, captions models, wallpapers, queue), mutexes `Local\Shinji.*`, pipe
`Shinji.<session>`, Run value `Shinji`. A Kairos install on the same PC is not touched.
