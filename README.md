<p align="center">
  <img src="assets/branding/png/wordmark.png" alt="SHINJI — Capture. Enhance. Create." width="520">
</p>

**Shinji** is a local-first Windows 10/11 (x64) desktop application for recording gameplay, enhancing it and preparing
it for TikTok with the best quality that can actually be measured. No account, no cloud processing, no telemetry.

> **Status: first test builds (0.1.0).** Recording and instant replay (the Kairos engine on OBS's libobs), the Shinji
> Quality Engine, TikTok Studio, Production and Quality Checker, AI upscaling (Real-ESRGAN), frame interpolation (RIFE),
> motion blur and grading looks are in. What is verified and what is not: [TEST_RESULTS.md](TEST_RESULTS.md),
> [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md), [DEVELOPMENT_PROGRESS.md](DEVELOPMENT_PROGRESS.md).

## Download (Windows 10/11, 64-bit)

**[Download Shinji-Setup.exe](https://github.com/Sattxm/Shinji/releases/latest/download/Shinji-Setup.exe)**: the newest
build that passed every automatic check on a Windows machine (installed, started, a replay saved, a recording and a
screenshot made and checked). Each release page lists exactly what was checked. Everything is inside the installer: the
recording engine, FFmpeg, RIFE, Real-ESRGAN and their models.

The installer is not code-signed yet: if Windows says "Windows protected your PC", click **More info**, then **Run
anyway**. The AI features need a graphics driver with Vulkan (any current NVIDIA, AMD or Intel driver). Shinji then
starts in the tray (by the clock) and keeps an instant replay: press `Alt+F8` in a game to save the last minutes.

**Or build it on your own Windows PC:** download this source (Code → Download ZIP, or `git clone`), then double-click
**`build.bat`**. It downloads what it needs (.NET SDK, Inno Setup, OBS's recording engine, the bundled tools), builds
`releases\Shinji-Setup.exe` and offers to install it. About 20 to 40 minutes the first time, 15 GB free space.

## Using Shinji

| Key | What it does |
|---|---|
| `Alt+F8` | Save the instant replay (the last minutes) as a clip |
| `Alt+F7` | Start or stop a recording |
| `Alt+F12` | Screenshot |
| `Alt+F6` | Turn the instant replay on or off |

Keys can be changed on the Hotkeys page. Clips open in the library and the editor; **Share** makes a copy that fits
Discord's 20, 50 or 500 MB limits. **TikTok Studio** prepares a clip for TikTok: choose the clip, keep **Auto Quality**
and **Vertical 9:16**, optionally a look, AI upscaling or interpolation, then **Export for TikTok** and open TikTok's own
upload page. **Production** shows the export queue; **Quality Checker** compares the original with the export.

## What is here

- **Recording foundation** — a modified  1.2.1 (C#/.NET 10, WPF, libobs
  32.2.2): game/window/display capture, instant replay on disk or in RAM, hardware encoders with fallback, separate audio
  tracks, webcam, Smart Save, screenshots, library, editor, captions, hotkeys, tray. Renamed and made independent
  (own storage, mutexes, installer identity, no upstream update feed).
- **Shinji Quality Engine** (`src/Shinji.Quality`) — analyses a clip (codec, colour, HDR, timing, real unique fps),
  recommends what would actually help, and prepares it with versioned methods: **Auto Quality**, **Turbo** (original
  video kept byte-for-byte, proven by packet SHA-256), **Safe 60**, **Studio**, **Maximum Quality** (master + delivery
  from one decode) and an **Experimental Lab**. Every output is validated before it is saved; nothing is ever written
  over a source or an existing file.
- **`shinji-sqe`** — the engine from a terminal:

  ```bash
  shinji-sqe probe clip.mp4 --unique
  shinji-sqe plan clip.mp4 out.mp4 --method studio --vertical 1080 --fit blur
  shinji-sqe export clip.mp4 out.mp4 --method auto
  shinji-sqe compare master.mp4 served.mp4
  ```

- **Visual identity** — original mark and wordmark, Captain Purple / Captain Gold / Obsidian themes, Home wallpaper from
  your own local images.

## What Shinji will not do

It does not alter MP4 containers to describe a video falsely (header timescale tricks, ghost frames, decoy tracks,
malformed boxes), and it never claims TikTok will deliver 4K, 60 fps or 120 fps because a local file has them.
[TIKTOK_METHODS.md](TIKTOK_METHODS.md) explains the methods, the rejected techniques and how to run retention tests.

## Build

Requirements: .NET SDK 10. On Windows, `dotnet build Shinji.sln`. The engine's tests need FFmpeg and FFprobe on PATH:

```bash
dotnet test tests/Shinji.Quality.Tests -c Release
```

Release packaging (OBS runtime, FFmpeg bundle, installer) is described in [DEPENDENCIES.md](DEPENDENCIES.md).

## Documentation

[SHINJI_MASTER_SPEC.md](SHINJI_MASTER_SPEC.md) · [ARCHITECTURE.md](ARCHITECTURE.md) ·
[DESIGN_SYSTEM.md](DESIGN_SYSTEM.md) · [SOURCE_AUDIT.md](SOURCE_AUDIT.md) · [TEST_RESULTS.md](TEST_RESULTS.md) ·
[BENCHMARKS.md](BENCHMARKS.md) · [ASSET_MANIFEST.md](ASSET_MANIFEST.md) · [CHANGELOG.md](CHANGELOG.md)

## License

GPL-2.0-or-later, the same as Kairos and libobs. Shinji is a modified version of Kairos 1.2.1 by BasilForge; the first
commit of this repository is the unmodified upstream source. Third-party components and their licences:
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Shinji is an independent project, not affiliated with or endorsed by TikTok/ByteDance, BasilForge, or the owners of any
game or franchise. No character artwork is included; Home shows only images you import yourself.
