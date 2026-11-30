# Changelog

Shinji is a modified version of Kairos 1.2.1 (BasilForge, GPL-2.0-or-later). This file lists Shinji's changes; the git
history has every one, starting from the unmodified upstream import.

## Unreleased (0.1.0 development)

### Added
- **Shinji Quality Engine** (`src/Shinji.Quality`, cross-platform): source analysis (codec, colour, HDR, rotation,
  audio tracks, CFR/VFR timing, unique fps), real hardware-encoder detection, per-family rate control, H.264 levels,
  versioned methods (Auto, Turbo, Safe 60, Studio, Maximum Quality, lab methods), filter graph (BT.709 normalisation,
  HDR tone mapping, CFR, drop/blend frame-rate reduction, fill/fit/blurred background/manual crop, grading, CAS),
  validation before promotion (structure, fast start, codec/profile/level, size, colour tags, measured fps, CFR, audio,
  duration, full decode, Turbo packet SHA-256), immutable jobs with real progress/ETA and cancellation, persistent
  render queue, PSNR/SSIM/VMAF metrics.
- **TikTok Studio page** in the window, wired to SQE (method, framing, options, plan explanation, queue progress,
  validation checks, official upload links).
- **Fast motion blur** (spec §53): real frames blended with equal/pyramid/Gaussian/vegas weights, shutter angle for
  high-frame-rate sources, scene-cut protection; HUD-like static pixels stay sharp.
- **RIFE frame interpolation** (spec §52): rife-ncnn-vulkan worker, v4 models, scene-cut protection, lossless
  intermediate; refuses to re-interpolate genuine motion.
- **Real-ESRGAN AI upscaling** (spec §50–§51): worker with quality modes and content types, chunked streaming, VRAM
  out-of-memory retry, supersampling via the export's high-quality downscale; offered in TikTok Studio when installed.
- **Everything bundled for Windows**: static FFmpeg 9.1 (x264, x265, SVT-AV1, NVENC, AMF, Quick Sync, zimg, VMAF), RIFE
  and Real-ESRGAN workers with models, all built from pinned sources (`tools/windows/`); release script stages and checks
  them; `windows-build.yml` builds, tests on Windows and produces the installer and a portable zip.
- **Production** and **Quality Checker** pages over one shared render queue; queue pause/resume and export history.
- **Benchmarks and retention tests** (spec §69–§70): `shinji-sqe bench` (candidates measured against an identically
  framed lossless reference, stored in benchmarks.jsonl) and `shinji-sqe retention add|record|due|list`.
- **Grading looks** (spec §49): Dead by Daylight, Fortnite, Rocket League, Call of Duty and universal presets plus optional
  Shinji creative looks, with vibrance, white balance, tone curve, split toning, vignette and intensity (GRADING_PRESETS.md).
- `shinji-sqe` command-line tool (probe, encoders, methods, plan, export, validate, compare).
- 81 automated SQE tests against real FFmpeg (3 of them run real RIFE inference when the runtime is installed).
- Original branding: mark, wordmark, app/installer/tray icons (16–256 px), installer wizard art.
- Themes: Captain Purple (default), Captain Gold, Obsidian, selectable live from General → Theme.
- Home wallpaper: import a local image (copied into Shinji's data folder), subject side, opacity, brightness; shown in
  Home's stage only while nothing records.
- Project documentation (SOURCE_AUDIT, ARCHITECTURE, DESIGN_SYSTEM, ASSET_MANIFEST, DEPENDENCIES, TIKTOK_METHODS,
  BENCHMARKS, TEST_RESULTS, KNOWN_LIMITATIONS, DEVELOPMENT_PROGRESS, CLAUDE/AGENTS).

### Changed
- Renamed throughout (namespaces, assembly, project, installer, language files, environment variables, mutexes, pipes,
  Run key, data folders) so Shinji installs and runs independently of Kairos.
- Tray state colours: recording red `#EF4444`, active gold, saved green, error amber, idle muted.
- Custom themes read the video area's colours from the derived default palette.

### Removed / turned off
- Updates from the upstream project (no feed until Shinji publishes its own releases).
- Upstream Discord and donation links.
- In-game ReShade injection (prebuilt DLLs not shipped; feature gated off; cleanup of older installs still works).
- Steam achievement editor (unlock/lock).
- Upstream third-party game art on the Gaming page (replaced with an original picture) and upstream docs/screenshots.

### Fixed
- HDR + blurred background export crashed FFmpeg 6.1 (heap corruption in `boxblur` after zscale); normalised to yuv420p
  after tone mapping.
