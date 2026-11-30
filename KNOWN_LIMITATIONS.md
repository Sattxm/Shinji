# Known limitations

Status as of 2026-11-30. Everything here is either not built yet, not verifiable in the development environment, or a
deliberate decision. Nothing listed here is presented as working anywhere else.

## Not verified (needs a Windows PC, a GPU or a game)

The development environment was a Linux container without GPU or Windows; Wine 9.0 aborted at prefix creation there.

| Area | State |
|---|---|
| Recording, replay buffer, game/window/display capture, hotkeys, tray, multi-monitor, audio tracks, webcam | Inherited from Kairos 1.2.1 and **unchanged** in the engine; **not run** by the Shinji work. Needs manual verification on Windows (TEST_RESULTS.md) |
| Hardware encoders (NVENC, AMF, QSV) in SQE | Argument mapping unit-tested; **no real hardware encode run**. Detection correctly reported them unavailable here |
| Every WPF change (theme seeds, tray/app icon drawing, wordmark, Home wallpaper, theme presets, wallpaper card) | **Compiles** (0 warnings, 0 errors) but **not seen running**. Run `Shinji.exe --render status out.png` in a development build on Windows for screenshots |
| Installer | Inherited scripts updated for Shinji's name and art; **not built** (needs Windows, Inno Setup, Velopack, the OBS runtime) |
| Kairos's own test suite (`tests/Shinji.Tests`, Windows-only) | **Not run.** Some tests will need updating for Shinji's changes: update URLs (empty release feed), theme colours (new seeds), removed game-filter fixture DLL |
| Captions download | Points at the upstream release asset with its pinned SHA-256; not exercised |

## Not built yet (planned, see DEVELOPMENT_PROGRESS.md)

- The spec's nine-page navigation. The app still has Kairos's pages; **TikTok Studio, Enhance, Production and Quality
  Checker pages do not exist in the window yet**. The engine behind them exists (SQE + `shinji-sqe` CLI).
- First-run hardware wizard (spec §37), startup brand reveal (§22), performance modes (§73).
- Real-ESRGAN upscaling, AI supersampling, Balanced (optical-flow) and High Quality (RIFE-assisted, shutter-weighted)
  motion blur, Render AI Preview and its cache (§50–§54). **Built:** Fast motion blur (real frames blended with weighting
  curves and shutter angle, scene-cut protection) and RIFE interpolation (worker process, scene-cut protection, lossless
  intermediate), both in SQE and offered in TikTok Studio.
- RIFE on Windows: the release layout must ship `ai\rife\rife-ncnn-vulkan.exe` and `ai\rife\models\rife-v4.6` (MIT);
  not packaged yet. The runtime needs image sequences: a temporary PNG folder beside the output (roughly 1–3 MB per
  1080p frame, input + output), deleted after each job. Interpolation is only offered when the runtime is found.
- Live colour grading in the editor with preview/export parity (§48); SQE supports export-side `eq` and `.cube` LUTs only.
- Game-specific quality profiles (§64) and gaming grading presets (§49).
- Benchmark database and controlled retention-test tracking (§69, §70); the metrics and protocol exist.
- Bundled `ffmpeg.exe`/`ffprobe.exe` with a pinned hash (`tools/get-ffmpeg.ps1` to write).
- Self-update feed for Shinji (`AppInfo.ReleaseRepository` is empty, so updates are off).

## Deliberate decisions

- **No deceptive container techniques** (header timescale rescale, ghost frames, decoy tracks, malformed boxes). See
  TIKTOK_METHODS.md. Shinji never claims TikTok keeps 4K, 60 fps or 120 fps.
- **In-game ReShade injection removed** (prebuilt DLLs not shipped; `GameFilters.Available` gates the feature). Grading is
  applied to footage, not inside games. Removing filters an older install put beside a game still works.
- **Steam achievement editor turned off** (`AchievementEditorEnabled = false`): outside Shinji's scope and can break store
  terms. Trophy notifications remain.
- **No upstream support links**: Discord and donation links of Kairos's author were removed; the Donate page keeps only
  its report tools.
- **Character artwork not included.** The three approved wallpapers were not supplied, and copyrighted character art is
  not committed. Home uses the user's own imported images or a neutral background.
- **Kairos's third-party game art replaced** (Gaming page Vibrance picture, now an original abstract image).

## Environment-specific findings

- **FFmpeg 6.1 abort:** `boxblur` after zscale's float output aborts with heap corruption (`corrupted size vs. prev_size`,
  exit 134). Found by HDR + blurred-background export. SQE now normalises to `yuv420p` after tone mapping; regression
  covered by `Hdr_is_delivered_as_tagged_sdr`.
- **Engine explanations are English only** (plan lines, validation details); page labels are English and Arabic.
- **VMAF** is "not measured" with FFmpeg builds lacking libvmaf (the Linux test build). The Windows bundle must include it.
- **Official TikTok specifications** could not be fetched (network policy); values in TIKTOK_METHODS.md are marked
  "needs verification".
- **GitHub release downloads** were blocked, so Real-ESRGAN models, the OBS runtime and FFmpeg Windows builds could not be
  fetched or verified in this environment.

## Upstream-inherited behaviours to review

- The share panel posts to TikTok/X/Instagram by driving each site's own page in WebView2 when the user presses Post
  (inherited). Spec §67 prefers opening the official upload page; review before release, and never post without consent.
- Kairos's `tests/` reference `THIRD-PARTY-NOTICES.md` and README translations under `docs/`; `docs/` was not imported
  (upstream branding), so `ReadmeTests` will fail until Shinji has its own translated READMEs.
