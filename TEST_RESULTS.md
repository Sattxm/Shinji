# Test results

Latest run: 2026-11-30, Linux x64 container (4 vCPU, 15 GB RAM, no GPU), .NET SDK 10.0.115, FFmpeg 6.1.1 (Ubuntu build,
no libvmaf, no usable hardware encoders).

## Automated

| Suite | Command | Result |
|---|---|---|
| Shinji Quality Engine | `dotnet test tests/Shinji.Quality.Tests -c Release` (with `SHINJI_RIFE_EXE`, `SHINJI_RIFE_MODELS`, `VK_ICD_FILENAMES` set to the RIFE build and lavapipe) | **81 passed, 0 failed, 0 skipped** (≈50 s) |
| Same, without the RIFE runtime | — | the 3 RIFE tests are reported **Skipped** (verified), never passed |
| Shinji app build (Windows target) | `dotnet build src/Shinji/Shinji.csproj -c Release -p:EnableWindowsTargeting=true` | **Succeeded, 0 warnings, 0 errors** |
| Upstream Kairos build (baseline) | same, on the unmodified clone | Succeeded, 0 warnings, 0 errors |
| Shinji app tests (`tests/Shinji.Tests`, Windows-only) | — | **Not run** (needs Windows) |

### What the SQE suite covers (real FFmpeg, synthetic clips)

Clips are generated per run: 1080p60 H.264/AAC, vertical H.264 + Opus in MKV, 10-bit HEVC PQ HDR, variable frame rate,
144 fps, full-range BT.601, two audio tracks (Mix, Microphone), 30 fps duplicated to 60, 2560×1440, an MP4 without fast
start, a 20 s clip (cancellation), and random bytes (corrupt).

- Probe: codec, size, rate, colour, AAC-LC 48 kHz; HDR and 10-bit detection; corrupt input → `CorruptInput`.
- Timing: CFR vs VFR from packet timestamps; duplicates → unique fps ≈ 30 for 30-in-60; recommendations for HDR, high
  fps, full range, multiple tracks.
- Encoders: x264 works; hardware encoders only reported as working if a real encode succeeds.
- Planner: Auto → Turbo for compatible video; Auto → Safe 60 with reasons when the picture changes; explicit Turbo refuses
  to re-encode; HDR tone mapped; 144 fps → 60 with `tmix` blend; never raises the rate by repeating frames; source can't
  be the output; Maximum Quality is one FFmpeg run with two outputs and never plainly upscales the master.
- Exports (all validated before promotion): Turbo (video packets SHA-256 identical, Opus → AAC, original unchanged);
  Safe 60 1080×1920 High@4.2 BT.709 CFR; HDR → tagged SDR with blurred background; 144 → 60 fps blended; VFR → CFR;
  full-range BT.601 → limited BT.709 (Studio); chosen audio track becomes the only track; Maximum Quality master
  1440×2560 + delivery 1080×1920; cancel leaves no partial file and the source unchanged; corrupt source fails honestly
  and writes nothing; validator catches a file without fast start.
- Metrics: identical files → PSNR ∞ / SSIM 1; CRF 45 copy scores lower; VMAF reported as not measured without libvmaf.
- Queue: jobs run in order, Auto resolves per job; a job saved as running reloads as Interrupted and can be retried.
- Units: H.264 levels, per-family rate control, blur weights and shutter samples, NTSC rationals, method catalog
  (fallback rules, experimental gating, rejected techniques, broken override ignored), progress/ETA parsing, promotion
  never overwrites, composition filters, filter path escaping.

### Enhancement (added after the first run)

- Motion blur (unit): static pixels unchanged; with cut protection two shots are never mixed (and without it they are);
  motion averaged over the window ((0+60+0)/3 = 20); decimation 2 halves the frame count.
- Motion blur (export): 144 fps → 60 fps with a 360° shutter, valid and measured 60 fps; in-place blur at 60 fps valid and
  different from the unblurred export (PSNR 10–45 dB); a hard cut between two different patterns is detected (1–3 cuts)
  and not blended across; Turbo refused when blur is on.
- RIFE (real inference, rife-ncnn-vulkan built from source, run on lavapipe CPU Vulkan): 30 → 60 fps export valid with
  **> 50 unique fps** (repeated frames would give ~30); at a hard cut, in-between frames are kept as real frames; genuine
  60 fps is refused for re-interpolation; the image-sequence work folder is deleted afterwards.
- RIFE quality check outside the suite: given frames 20 and 22 of a 60 fps pattern, RIFE v4.6's middle frame scored
  **26.06 dB** PSNR against the real frame 21, versus 24.86 dB for a 50/50 blend and 22.23 dB for repeating frame 20.

### AI upscaling and packaging (second session)

- Real-ESRGAN (real inference, realesrgan-ncnn-vulkan built from source, lavapipe): a 2 s 160×90 clip upscaled to 320×180,
  all 60 frames across two streamed chunks, export valid; Turbo refused with upscaling; model/scale choice per quality and
  content (6 cases); a missing model is reported, never substituted; a missing Vulkan driver gives a plain message.
- Suite total after this session's later work (Production/Checker engine, benchmarks, retention, grading looks):
  **99 passed, 0 failed, 0 skipped** with both AI runtimes (6 of them real RIFE / Real-ESRGAN inference).
- Windows binaries (static checks only, not run): ffmpeg.exe/ffprobe.exe import only Windows system DLLs and contain
  libx264, libx265, libsvtav1, h264/hevc/av1_nvenc, h264/hevc_amf, h264/hevc_qsv, h264_mf, zscale, libvmaf, tonemap,
  cas, tmix, mpdecimate, scdet; rife-ncnn-vulkan.exe and realesrgan-ncnn-vulkan.exe import only KERNEL32, OLEAUT32,
  msvcrt, ole32 and the driver's vulkan-1.dll. The first AI build imported libgomp-1.dll (would fail on every PC): caught
  by the static check, fixed (static OpenMP), and the build script now refuses any foreign DLL.
- Workflows: `actionlint` passes on all workflow files; they now run on GitHub (see the Windows section below).

### Defect found by the suite

`Hdr_is_delivered_as_tagged_sdr` exposed an FFmpeg 6.1 abort (exit 134, heap corruption in `boxblur` after zscale's
float output). Fixed in `FilterGraph.ColorToBt709` by normalising to `yuv420p`; 70/70 after the fix.

## Manual end-to-end (CLI)

`shinji-sqe export game.mp4 out.mp4 --method studio --vertical 1080 --fit blur --sharpen 0.3` on a 6 s 1920×1080
60 fps clip: 12 of 12 checks passed (structure, fast start, H.264 High@4.2, 1080×1920, yuv420p, BT.709, 60 fps measured,
CFR, AAC-LC 48 kHz stereo, duration 6 s, clean decode). Wall time 11.9 s on 4 vCPU (x264 `slow`).

## Final verification, build 13 (published as test-build-13), 2026-11-30

`tools/ci/verify-install.ps1` on GitHub's Windows Server 2025 machine (4 cores, no graphics card), on the published files:

- Installer: **38 of 38 checks passed**. Silent install; files, shortcut, Apps & features entry; bundled tools start;
  engine keeps the instant replay while a full-screen app (the test window) is in front; replay clip 20 s, recording
  6 s, screenshot: each decodes, shows the moving screen, sound and picture in sync (within 0.06 s); engine answers in
  0.2 s; closing ends every process; a double-click opens the window; all 13 side-bar pages open with the window
  responding (screenshots in the run's results); closing the window keeps the recorder in the tray; uninstall removes
  program, shortcut and entry; installing again records.
- Portable zip: **26 of 26 checks passed** (the same, without install/uninstall; Visual C++ runtime app-local).
- Usage on that machine (software rendering, CPU encoder x264, 1024x768): idle with the replay 23-28% of the machine,
  ~230 MB; recording 23-27%, ~250 MB; window open ~1% CPU, ~320 MB. Not representative of a PC with a graphics card,
  where libobs renders and encodes on the GPU.
- Engine tests 94 of 99 (RIFE x2 and Real-ESRGAN fail on the software Vulkan driver; HDR 10-bit detection; benchmark
  reference), app tests 1137 of 1144.
- By design, Shinji keeps its instant replay only while a game (full-screen app) is in front and otherwise shows
  "Waiting for a game" (build 12 found this when the test window was gone).

## Windows (GitHub Actions, windows-2025, no graphics card), build 9, 2026-11-30

Run by `.github/workflows/windows-build.yml` on the packages that are published (Releases page, `test-build-9`).

| Check | Result |
|---|---|
| Portable zip (`Shinji-portable-win-x64.zip`) extracted into a fresh folder, `Shinji.exe` started from there (`tools/ci/verify-install.ps1 -Portable`) | **Passed**: engine started (libobs 32.2.2, obs_x264), instant replay saved (10 s), recording (6 s), screenshot; every file decodes, has the expected length and shows the screen (a full-screen magenta window with a moving square: black or frozen captures fail); app-local Visual C++ runtime present |
| Installer (`Shinji-Setup.exe`) installed silently, installed Shinji started the same way | **Passed** (22 of 22 checks, same as above plus Start menu shortcut and Apps & features entry) |
| Bundled tools started from the package (FFmpeg encoders/filters, test encode, RIFE, Real-ESRGAN load) | **Passed** |
| Quality Engine tests against the bundled FFmpeg 9.1 / RIFE / Real-ESRGAN | **94 of 99 passed**. Failing: RIFE (2) and Real-ESRGAN (1) on Mesa's software Vulkan driver (crash / "invalid gpu device": need a real graphics card), HDR 10-bit detection with FFmpeg 9.1's ffprobe, the benchmark's lossless reference |
| App tests (`tests/Shinji.Tests`, classes a build machine can run) | 1137 of 1144 (build 7); 5 inherited Kairos tests about logo colours and the removed filters page |
| Page screenshots (`--render`, development build) | **Passed** (status, studio, production, checker, clips, capture, general, quality; English and Arabic) |
| Recording self-tests (development build) | Did not complete: `--selftest-host` reports obs-nvenc not loading (no NVIDIA driver) and the script stopped after it; not investigated |

Found and fixed by these runs: TikTok exports were refused by validation with FFmpeg 9.1 (colour tags taken from frames;
fixed with `setparams`), the bundle check's test encode, a broken update-notes link with no release feed, Real-ESRGAN's
SSH submodules, and design-system/language test violations in the new pages.

On a Windows 11 PC with Smart App Control, the installer stopped with "Error 4551: An Application Control policy has
blocked this file" (Inno Setup runs its unsigned setup engine from %TEMP%). The portable zip runs nothing from %TEMP%;
Smart App Control may still block unsigned `Shinji.exe` itself: only code signing fixes that with it on.

## Requires manual verification on Windows (not passed, not failed)

Game and window capture in real games (DirectX/Vulkan/OpenGL), hardware encoders (NVENC, AMF, Quick Sync) and their
fallback, RIFE and Real-ESRGAN on a real graphics card, separate audio tracks with real devices, hotkeys pressed by a
user, recording recovery, multiple monitors, webcam, high-DPI scaling, uninstall, captions download, Smart App Control
(unsigned builds). Display capture, replay, recording and screenshots of the packaged app were verified above on a
machine without a graphics card.
