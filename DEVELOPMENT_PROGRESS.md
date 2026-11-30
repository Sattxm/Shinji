# Development progress

Milestones from SHINJI_MASTER_SPEC.md §82. "Done" means implemented **and** verified as stated in TEST_RESULTS.md;
anything only compiled is marked so.

## Milestone 0 — Research and baseline: **done (Windows runtime baseline pending)**

- [x] Independent repository; first commit is the unmodified Kairos 1.2.1 import (provenance for GPL §2a).
- [x] All referenced repositories cloned and read; SOURCE_AUDIT.md with SHAs, licences, files, classification.
- [x] Licences checked; GPL-2.0-or-later kept; deceptive techniques identified and rejected (measured for the 120 fps method).
- [x] Kairos builds (0 warnings, 0 errors, cross-targeted from Linux).
- [ ] Launch Kairos, verify recording, measure performance — **needs Windows + GPU**.
- [x] Architecture selected (ARCHITECTURE.md); dependency manifest (DEPENDENCIES.md).
- [ ] Official TikTok documentation — **pending** (host not reachable from the dev environment).

## Milestone 1 — Shinji foundation and design system: **implemented, compiled; UI not seen running**

- [x] Independent identity: names, namespaces, storage (`%LOCALAPPDATA%\Shinji`), mutexes, pipes, Run key, installer id.
- [x] No upstream update feed, support or donation links; captions engine pinned to its upstream asset hash.
- [x] Recording engine preserved unchanged.
- [x] Original branding (mark, wordmark, ICOs 16–256, tray, installer art).
- [x] Design tokens as theme seeds: Captain Purple (default), Captain Gold, Obsidian; live switching.
- [x] Home wallpaper: local import, decode-once cache, subject side, opacity, brightness; never downloaded.
- [x] Persistent settings (inherited store; new appearance fields normalised).
- [ ] Verify startup, recording and replay on Windows; screenshots via `--render`.
- [ ] Spec's sidebar (Home, Capture, Library, Editor, Enhance, TikTok Studio, Production, Quality Checker, Settings).

## Milestone 2 — Shinji Quality Engine: **engine done and tested; window pages not built**

- [x] FFprobe analysis, frame timing, unique fps, recommendations.
- [x] Shared media-processing layer (one planner, one runner).
- [x] Auto Quality, Turbo, Safe 60, Studio (+ Maximum Quality and four lab methods).
- [x] Validation before promotion; atomic, never-overwrite output.
- [x] Benchmark candidates via the CLI (`plan`/`export` per method) and metrics (`compare`).
- [x] 70 automated tests against real FFmpeg.
- [x] Basic TikTok Studio page in the window (compiled; not seen running): measured source, recommendations, method,
      framing, advanced options, plan explanation, queue progress, validation checks.
- [x] Official browser upload workflow: open video, show in folder, copy path, open TikTok upload / TikTok Studio.
      (Caption drafts and copy caption not yet.)
- [ ] Bundle a pinned FFmpeg build (`tools/get-ffmpeg.ps1`).

## Milestone 3 — Library and Editor: **inherited from Kairos, not yet extended**

Kairos already has a library, player, Simple and Advanced editors, 9:16, captions and overlays. Shinji-specific work
(After-Effects-style preview zoom/pan/pixel inspection, comparison views) not started.

## Milestone 4 — AI and professional enhancement: **in progress**

- [x] Fast motion blur: C# temporal blender between two FFmpeg processes (weighting curves, shutter angle, decimation,
      scene-cut protection, static pixels preserved); tested.
- [x] RIFE interpolation worker (rife-ncnn-vulkan as a separate process, v4.6 model, scene-cut protection, lossless
      intermediate, one final lossy encode); **genuinely run and measured** on CPU Vulkan.
- [x] Real-ESRGAN worker: quality modes (Fast/Balanced/High/Maximum detail), content types, chunked streaming (bounded
      disk), out-of-memory retry with smaller tiles, supersampling through the export's downscale; genuinely run.
- [x] Windows builds of FFmpeg (static, every encoder/filter SQE uses), RIFE and Real-ESRGAN from pinned sources; models
      pinned; packaged by release.ps1 (`ffmpeg\`, `ai\`) and checked by `tools/ci/check-bundle.ps1`.
- [x] Windows build pipeline (`windows-build.yml`): tools, OBS runtime (signed, pinned), tests on Windows with the bundled
      tools, screenshots, installer, portable zip with VC++ runtime. **Not run yet: needs a GitHub repository.**
- [ ] GPU selection UI, VRAM display; supersampling evaluation on real footage.
- [ ] Balanced/High Quality blur (optical flow; RIFE-assisted shutter sampling).
- [x] Gaming grading looks (§49): 19 game/universal presets + 5 optional creative looks, documented values
      (GRADING_PRESETS.md), vibrance, white balance, shadow lift/highlight roll, split toning, vignette, intensity;
      offered in TikTok Studio; each verified to render. Not tuned on real gameplay yet.
- [ ] Live grading in the editor with preview/export parity, scopes; saving/importing user looks.
- [ ] Render AI Preview with dependency-aware cache.

## Milestone 5 — Advanced TikTok functionality: **partly in the engine**

- [x] Maximum Quality, method versioning, Experimental Lab methods (engine).
- [x] Production page (queue + export history, pause/resume, reorder, cancel, retry) and Quality Checker page (four
      slots, measured properties, "Not verified" delivery, objective comparisons), over one shared queue (compiled).
- [x] Benchmark runner (manageable candidate matrix, lossless identically framed reference, time/size/bitrate/fps/
      timing/decode/PSNR/SSIM/VMAF/unique fps) with a JSON Lines database, and the retention-test log with checkpoints
      (initial/24 h/72 h/7 d, due list, delivered values only when measured): engine + CLI, tested.
- [ ] Benchmark/retention page in the window.

## Milestones 6–7 — Final design, performance, packaging: **not started**

## How to continue (next session)

1. Read CLAUDE.md, this file, KNOWN_LIMITATIONS.md, `git log`, and TEST_RESULTS.md.
2. On Windows: build, run, `--render` each page, verify recording/replay, fix any runtime binding issue in the new UI.
3. Add the TikTok Studio + Production pages wired to `Shinji.Quality` (RenderQueue, Planner explanation, validation).
4. Add `tools/get-ffmpeg.ps1` and bundle FFmpeg into `ffmpeg\` in the release layout.
5. Start milestone 4 with the RIFE worker (its models are in git) and Real-ESRGAN.
