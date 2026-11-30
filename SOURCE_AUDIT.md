# Source audit

Audit of the repositories named in SHINJI_MASTER_SPEC.md §5–§16, done 2026-11-30. Each was shallow-cloned at the commit
listed and its actual source read (not only its README). "Measured" means something was run in this audit; everything
else is from reading the code. Classifications follow §5.

**Environment limits during this audit.** Linux container, no GPU, no Windows. GitHub `git clone` worked; GitHub
*release downloads* were refused by the network policy (HTTP 403), and `developers.tiktok.com` and `decoy60fps.com`
did not resolve (not on the environment's allowed hosts). Items that depend on those are marked **pending**.

## Summary

| Source | Commit | License | Classification | Used in Shinji as |
|---|---|---|---|---|
| BasilForge/Kairos | `fb2a125` (v1.2.1) | GPL-2.0-or-later | **Primary foundation** | The whole application base (recording, library, editor, installer) |
| LBDecoy/decoy60fps-releases | `02c0e6c` (v2.5.4) | none (closed) | Incompatible (no source) | Workflow inspiration only; nothing reproduced |
| 7-u8/TikTok-Quality-Toolkit | `65744b1` | GPL-3.0 | Implementation reference | Ideas re-implemented: BT.709 tagging, zscale HDR→SDR, CAS after scaling, tmix blur; two techniques rejected |
| naveen-gunawardana/open-quality-method | `74ba151` | MIT | Directly reusable technique + reference | Packet/decoded SHA-256 verification, unique-fps, aligned metrics, retention checkpoints; patch profiles rejected |
| motebaya/tk-optimize | `51c78b4` | MIT | Implementation reference | Structural-verification approach; its transformation rejected |
| MisticGG/fps-method | `a4068e5` | **none** | Experimental / unusable code | Idea only (an HEVC lab arm); no code used |
| ut0ku/120fps-method | `65db978` | GPL-3.0 (file) / MIT (badge) | Unsuitable | Technique measured and rejected |
| youpzdev/tiktok-prep | `9ec9165` | Non-commercial licence | Incompatible | Nothing used |
| ryoqe/TikTok-Decoder | `80693b3` | MIT | Implementation reference | Hardware-encoder detection and loudness ideas |
| saifulyeop7/lumakeep | `f66f178` | MIT | Implementation reference | Turbo's "stream-copy what already works" policy |
| f0e/blur | `6fd0ecc` | GPL-3.0 | Implementation reference | Weighting curves re-implemented independently (C#) |
| xinntao/Real-ESRGAN | `a4abfb2` | BSD-3-Clause | Reference | Model family and licence; PyTorch not shipped |
| xinntao/Real-ESRGAN-ncnn-vulkan | `37026f4` | MIT | Directly reusable component (planned) | Native Vulkan runtime for AI upscaling (M4) |
| hzwer/ECCV2022-RIFE | `5d8adbd` | MIT | Reference | Model family and licence |
| nihui/rife-ncnn-vulkan | `a7532fc` | MIT | Directly reusable component (planned) | Native Vulkan runtime for interpolation (M4); models are in its git tree |
| Netflix/vmaf | `cf677ba` | BSD-2-Clause-Patent | Directly reusable (through FFmpeg) | VMAF via FFmpeg's libvmaf filter when present |
| FFmpeg, OBS Studio, OpenColorIO, Tencent/ncnn | not cloned | LGPL/GPL, GPL-2.0+, BSD-3, BSD-3 | Core dependencies | FFmpeg CLI (SQE), libobs 32.2.2 (through Kairos); OCIO not yet used |
| Official TikTok developer docs | — | — | **pending** (host blocked) | Spec values marked "needs verification" in TIKTOK_METHODS.md |

## 1. BasilForge/Kairos — primary foundation

- **URL** https://github.com/BasilForge/Kairos · **Commit** `fb2a125acb1a4819548e408cb8d85b281409df` (2026-11-29) · **Version** 1.2.1
- **License** GPL-2.0-or-later (LICENSE is GPL-2.0 text; README and THIRD-PARTY-NOTICES state "or later"). Same as libobs.
- **Language / stack** C# on .NET 10 (`net10.0-windows`), WPF + some WinForms, about 92,700 lines in 1,034 files.
  **libobs 32.2.2 through P/Invoke** (`src/Kairos/Native/Obs.cs`, 192 imports; `Engine/ObsHost.cs` loads `win-capture`,
  `win-wasapi`, `obs-nvenc`, `obs-ffmpeg`, `obs-x264`, `obs-qsv11`). The spec's assumption of a libobs foundation is correct.
- **Dependencies** FFmpeg.AutoGen 8.1.0, Microsoft.ML.OnnxRuntime 1.30.0 (Smart Save), Microsoft.Web.WebView2,
  Vortice.Direct3D11/DXGI/D3DCompiler 3.8.3 (GPU preview), Velopack 1.2.161 (install/update), QRCoder 1.6.0. OBS runtime
  binaries are staged by `tools/stage-runtime.ps1`; installer is Inno Setup (`installer/Kairos.iss`) wrapping Velopack.
- **Relevant files** `Engine/CapturePipeline.cs`, `Engine/Replay/*`, `Engine/EncoderCatalog.cs`, `Engine/EncoderFallback.cs`,
  `Engine/Audio/TrackPlanner.cs` (track 1 = full mix, then one track per source), `Engine/Edit/*` (editor and export),
  `Engine/Captions/*` (CrispASR/whisper.cpp, Vulkan), `Engine/Share/*` (TikTok/X/Instagram posting through each site's
  page in WebView2), `Settings/ThemePalette.cs` (seed-based theming), `App/GameFilters.cs` (ReShade injection).
- **Features confirmed in source** game/window/display capture, automatic game detection, instant replay on disk or RAM
  (up to 20 min), hardware encoders with fallback to x264, five audio sources on separate tracks, limiter and noise
  suppression, webcam layer, Smart Save (offline wake word), screenshots, library, player, Simple and Advanced editors,
  auto captions, hotkeys, tray, autostart, crash recovery, 8 languages incl. Arabic, Velopack updates.
- **Measured** builds with **0 warnings, 0 errors** on Linux with `-p:EnableWindowsTargeting=true` (dotnet SDK 10.0.115);
  a self-contained `win-x64` publish produces 278 files. **Not measured** recording, encoders, capture performance and
  the test suite (Windows-only executables; no Windows machine or GPU was available). Wine 9.0 aborted at prefix creation
  in this container, so the UI could not be launched either.
- **Limitations** Windows only; recording performance claims (12% of one core at 1440p60 on i9-13900K + RTX 4070 Ti)
  are upstream's, unverified here. Contains in-game ReShade injection and a Steam achievement editor (both turned off
  in Shinji, see CHANGELOG.md). Its Gaming page carried third-party game art (replaced in Shinji).
- **Recommendation** use as the foundation, keep its recording engine unchanged, add Shinji's modules beside it.

## 2. LBDecoy/decoy60fps-releases — Decoy60FPS

- **URL** https://github.com/LBDecoy/decoy60fps-releases · **Commit** `02c0e6c5d9e457b1f76c2fb1f45bb8d2b6ff0fbc` (2026-11-17)
- **Contents** only `announcements.json`, `remote_config.json`, `version.json` (v2.5.4, installer SHA-256 listed). **No
  application source, no licence.** The public repository has not become open source.
- **What the public files state** (announcements, en/ar): lanes named "Max Quality" and "Safe 60", a "120 FPS" switch on
  Max Quality, "Motion Blur" that retries without the GPU, a licence key, and posting through a TikTok page
  ("TikTok page stopped waiting"). `remote_config.json` has `"upload_body": "buffer"`.
- **Website** decoy60fps.com could not be reached from this environment (**pending**).
- **Recommendation** inspiration for workflow and naming only. Its algorithms are unknown and are not claimed to be
  reproduced; no activation is bypassed; no branding is used.

## 3. 7-u8/TikTok-Quality-Toolkit

- **Commit** `65744b118833405195e4cd7380c9702c700ef37f` (2026-10-16) · **License** GPL-3.0 · **Language** Python (28 files, ~6,850 lines)
- **Paths verified** `toolkit/`, `tools/`, `tests/`, `build_tools/`, `tiktok_toolkit.py` all exist.
- **Relevant files** `toolkit/encode.py` (50,000 kbps CBR H.264 High for NVENC/AMF/QSV/x264, BT.709 tags, lanczos,
  CAS after scaling, `minterpolate` fallbacks), `toolkit/color.py` (HDR10/HLG → SDR with zscale, BT.2390 curve),
  `toolkit/motionblur.py` (`tmix` + `framestep`, f0e `.cfg` import), `toolkit/esrgan.py` and `rife.py` (ncnn executables),
  `toolkit/fps_patch.py` (rewrites `mvhd`/`mdhd`), `toolkit/ghost.py` (ghost-frame transform), `toolkit/linkcheck.py`
  (reads the renditions a posted video serves), `toolkit/i18n.py` (English/Arabic).
- **Measured** `fps_patch.py` on a 4 s, 60 fps, 240-frame clip (mode "method", to 30 fps): the patched file still holds
  240 frames and declares 4.0 s, but its sample table now spans **7.97 s** (last video PTS 7.966 s, `r_frame_rate` 30/1).
  The container contradicts itself, which is deliberately inconsistent metadata (spec §10, §62). **Rejected.**
  `ghost.py` inflates the declared frame count with samples pointing at one 8-byte filler NAL. **Rejected.**
- **Reused (independently re-implemented, no code copied)** explicit BT.709/limited tagging; the zscale linearise → tone
  map → BT.709 chain for HDR; sharpening only after the final scale; tmix-based blending; the idea of checking a posted
  video's served renditions (Shinji Verify, only through authorised paths).
- **Recommendation** reference only. Copying its GPL-3.0 code would make Shinji's combined distribution GPL-3.0 (possible,
  since Kairos is "or later", but not needed for what was used).

## 4. naveen-gunawardana/open-quality-method (OQM)

- **Commit** `74ba151a502f2c7482cda7079e76901627d7440d` (2026-11-25) · **License** MIT · **Language** Python (program), TypeScript (website)
- **Relevant files** `program/oqm/ff.py` (`stream_hash`: SHA-256 of copied packets with `-f hash`; `decoded_hash`),
  `verify.py` (video bitstream identical, decoded frames identical, frame count/rate, duration within one frame, clean
  decode), `compare.py` (local manifest + `retention.csv` with 24 h / 72 h / 7 d checkpoints), `measure.py` (unique fps by
  `mpdecimate`, SSIM/PSNR/VMAF after aligning rate and size), `patches.py`, `docs/METHOD.md`, `docs/TEST-PROTOCOL.md`.
- **Telemetry** optional patch-event reporting to the project's server (`OQM_TELEMETRY_URL`). **Not incorporated.**
- **Patch profiles** `reference` adds a decoy audio track whose inflated sample tables point at existing bytes,
  `trailing-pad` appends a malformed `VOID` box, `mvhd-unknown-duration` declares an unknown duration. These are
  deliberately misleading or invalid structures. **Rejected** (spec §10, §62). `faststart` and stripping identifying
  metadata are legitimate and Shinji does both (without writing a fake encoder tag).
- **Reused** the verification technique (packet SHA-256 for Turbo, decoded SHA-256 available, unique fps, aligned metrics)
  in `Shinji.Quality/Validation` and `Metrics`; the retention-checkpoint protocol shapes TIKTOK_METHODS.md §Retention tests.
- **Recommendation** directly reusable technique; MIT attribution kept in code comments.

## 5. motebaya/tk-optimize

- **Commit** `51c78b4ca4b9c3ae6739879566ad22170c5d9886` (2026-10-13) · **License** MIT · **Language** Python (29 files) with pytest regression suite
- **Relevant files** `tk_optimize/boxes.py`, `parser.py`, `verifier.py`, `transformer.py`, `method_stream.py`,
  `method_patch.py`, `tests/test_structural.py`, `tests/test_regression.py` (byte-identical reference output).
- **Finding** its default `trace` transformation "extends video sample tables" and "adds shared non-picture samples",
  i.e. the ghost-sample family. **Rejected.** Its default delivery bitrate range (15–20 Mbps) agrees with the spec's
  Safe 60 starting point.
- **Reused** the approach of re-parsing every output and checking structural invariants (Shinji's `Mp4Boxes` reader and
  `OutputValidator`), written independently.

## 6. MisticGG/fps-method

- **Commit** `a4068e501da4ad9926bb76a872f22917e43b0d7a` (2026-05-18) · **License none** · C# Avalonia (3 source files)
- Re-encodes to H.265 60 fps, then "patches a metadata box" so TikTok "skips its recompression step" (README).
- **No licence: no code may be reused.** The only idea taken is a legitimate HEVC delivery arm (`lab.hevc-1080p60`,
  experimental) for retention tests. The box patch is not implemented.

## 7. ut0ku/120fps-method

- **Commit** `65db9786d02bb7c9838042c9feab947d9465a519` (2025-09-19) · LICENSE file GPL-3.0, README badge says MIT
  (inconsistent) · C++/Qt (`mainwindow.cpp`: `patch_mdhd`, `patch_mvhd` with a divider)
- The original "120 FPS method": divides timescale and duration in the headers. Same measured inconsistency as §3.
  **Rejected.**

## 8. youpzdev/tiktok-prep

- **Commit** `9ec9165f4a9ccb3c4a0396b7b02ffc158e836ddc` (2026-11-16) · **"TikTok Prep Tool Non-Commercial License 1.0"** · Python + FFmpeg
- `mp4mask.py` "masks" the container (x264 SEI marker handling, sample-table appends). Licence is not GPL-compatible
  and the technique is a masking one. **Nothing used.**

## 9. ryoqe/TikTok-Decoder

- **Commit** `80693b34d50b7aa96ff7adeb529ca1e79c2eb383` (2026-08-01) · **License** MIT · Python (11 files: `analyzer.py`,
  `converter.py`, `hwaccel.py`, `batch.py`, `downloader.py`, GUI)
- Hardware-encoder detection (NVENC/QSV/AMF/MediaFoundation), LUFS normalisation, CRF 16–28. Not run in this audit.
- **Reused** the idea of proving an encoder works by trying it; Shinji's `EncoderCatalog` does a real 5-frame encode.

## 10. saifulyeop7/lumakeep

- **Commit** `f66f178fb092581d189dee27b72df92f45a8ac3f` (2026-10-25) · **License** MIT · JavaScript (browser: MP4Box.js, FFmpeg.wasm)
- Policy: stream-copy what already works, return a compliant H.264/AAC 1080p60 file byte-identical, re-encode only the
  streams that need it; states plainly that TikTok re-encodes regardless. Claims 66 unit tests (not run here).
- **Reused** the policy for Turbo and Auto Quality.

## 11. f0e/blur

- **Commit** `6fd0eccf7bf1c142a80473a8b0b937558e498975` (2026-05-12) · **License** GPL-3.0 · C++ (CMake, vcpkg) + VapourSynth Python
- `src/common/weighting.cpp`: equal, ascending, descending, pyramid, gaussian, gaussian_sym, vegas, divide.
  `src/vapoursynth/blur.py`: optional deduplication (RIFE), interpolation by SVP or RIFE to a high rate, then blending
  `(video_fps / output_fps) × blur_amount` frames with the chosen weights.
- **Reused** the model only; `Shinji.Quality/Blur/BlurWeights.cs` implements the standard curves independently. Shinji's
  >60 fps reduction blends real recorded frames; interpolation-assisted blur (RIFE) is milestone 4.

## 12–15. Real-ESRGAN and RIFE

| Repo | Commit | License | Notes |
|---|---|---|---|
| xinntao/Real-ESRGAN | `a4abfb2979a7bbff3f69f58f58ae324608821e27` (2024-04-03) | BSD-3-Clause | PyTorch reference; `weights/` holds only a README (weights are GitHub release assets, not downloadable here) |
| xinntao/Real-ESRGAN-ncnn-vulkan | `37026f49824c5cf84062e7c6a5dd71445dcf610f` (2022-04-24) | MIT | Native Vulkan executable (ncnn); models ship in release zips, **not** in git; last commit 2022 (unmaintained, but stable) |
| hzwer/ECCV2022-RIFE | `5d8adbdd40e12c2c8f91930eff838aebe561c086` (2025-09-10) | MIT | PyTorch reference |
| nihui/rife-ncnn-vulkan | `a7532fc3f9f8f008cd6eecd6f2ffe2a9698e0cf7` (2022-10-23) | MIT | Native Vulkan executable; **models are in git**: rife, rife-HD, rife-UHD, rife-anime, v2, v2.3, v2.4, v3.0, v3.1, v4, v4.6 |

- **Recommendation** ship the ncnn-vulkan executables as isolated worker processes (no Python, PyTorch or CUDA for users);
  models as optional packages with URL, version, size, SHA-256 and licence (DEPENDENCIES.md). Real-ESRGAN model weights
  carry their own licence terms (BSD-3-Clause per the project); to be recorded per file when fetched.

## 16. Netflix/vmaf

- **Commit** `cf677baaa039723876fff8c2677164f25102e684` (2026-11-16) · **License** BSD-2-Clause-Patent · C (`libvmaf`) + models
- Used through FFmpeg's `libvmaf` filter. The FFmpeg 6.1 used for tests here is built without it, so SQE reports VMAF as
  "not measured (this FFmpeg was built without libvmaf)"; the Windows bundle is chosen to include it.

## 17. Official TikTok documentation (pending)

The four `developers.tiktok.com` pages in §16 could not be fetched (host not allowed by this environment's network
policy). No value from them is used as verified. TIKTOK_METHODS.md lists the values Shinji currently assumes, each
marked **needs verification**, and the methods expose them as parameters so they can be corrected without code changes.

## Licensing decision

- Kairos and libobs are GPL-2.0-or-later; Shinji keeps **GPL-2.0-or-later** for its own code so the combination stays
  distributable under GPL-2.0 *or* GPL-3.0.
- No GPL-3.0-only code (Toolkit, f0e/blur, 120fps-method) was copied; if any is added later, the combined distribution
  must be GPL-3.0-or-later (allowed by "or later").
- Apache-2.0 components inherited from Kairos (openWakeWord models, Noto Emoji) are compatible with GPL-3.0; for a strict
  GPL-2.0 distribution they are data files shipped beside the program. Keep this in mind when choosing the release licence.
- Unlicensed or non-commercial sources (fps-method, tiktok-prep) contribute no code.
