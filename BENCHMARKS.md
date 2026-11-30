# Benchmarks

Only measured numbers appear here, with the hardware they came from. Nothing is extrapolated to other machines.

## SQE export throughput (development container)

Hardware: 4 vCPU x86-64 (cloud VM), no GPU. FFmpeg 6.1.1 (x264 software encoding only).

| Input | Method / options | Output | Wall time | Notes |
|---|---|---|---|---|
| 6 s, 1920×1080, 60 fps, H.264 (synthetic test pattern) | Studio, 1080×1920 blurred background, CAS 0.3 | 5.1 MB, all 12 checks passed | 11.9 s | Includes analysis, encode (x264 `slow`, CRF 17) and full validation (probe, timing, full decode) |
| SQE test suite (70 tests, ~20 encodes of 1–2 s clips) | mixed | all passed | ≈30 s | Indicative only |
| 2 s, 640×360, 30 fps + AAC | Safe 60 with `--interpolate 60` (RIFE v4.6 on **llvmpipe CPU Vulkan**, no GPU) | 120 frames, 58.74 unique fps, all checks passed | 43.6 s | CPU-only fallback speed; GPU speed not measured here |
| SQE test suite incl. motion blur and RIFE (81 tests) | mixed | all passed | ≈50 s | Indicative only |

Synthetic test patterns compress very differently from gameplay; real gameplay clips (Dead by Daylight, Fortnite,
Rocket League, Call of Duty) are needed before default quality values are tuned (spec §60, §64).

## Method comparison (`shinji-sqe bench --lab`, synthetic 6 s 1920×1080 60 fps clip, 4 vCPU, x264/x265 CPU)

Each candidate framed 1080×1920 (fill) and compared with the **source framed the same way, encoded losslessly** (so the
numbers measure the encode, not the crop). VMAF "n/m": this Linux FFmpeg has no libvmaf (the bundled Windows build does).

| Candidate | Time | Size | Bitrate | Frame | fps | PSNR | SSIM | Unique fps |
|---|---|---|---|---|---|---|---|---|
| Safe 60 | 5.7 s | 4.1 MB | 5.7 Mbit/s | 1080×1920 | 60 | 50.0 dB | 0.9986 | 60 |
| Studio | 7.1 s | 6.3 MB | 8.9 Mbit/s | 1080×1920 | 60 | 54.4 dB | 0.9993 | 60 |
| Lab: HEVC 1080p60 | 17.5 s | 4.4 MB | 6.2 Mbit/s | 1080×1920 | 60 | 53.1 dB | 0.9991 | 60 |
| Lab: 1440p60 | 11.2 s | 9.0 MB | 12.6 Mbit/s | 1440×2560 | 60 | 55.6 dB | 0.9994 | 60 |
| Lab: CBR 50 Mbps | 8.9 s | 24.7 MB | 34.4 Mbit/s | 1080×1920 | 60 | 71.7 dB | 1.0000 | 60 |

Reading: all candidates are transparent locally on this easy synthetic clip; the constant 50 Mbit/s arm is near-lossless
but four times Studio's size. Whether any of them survives TikTok's re-encode better is unknown until retention tests
(`shinji-sqe retention ...`) record what is actually delivered. Real gameplay will compress far harder than this pattern.

## AI upscaling quality (measured, synthetic pattern)

| 2× upscale of a 320×180 frame, compared with the true 640×360 frame | PSNR |
|---|---|
| Bicubic resize | 29.87 dB |
| Real-ESRGAN realesr-animevideov3-x2 | 26.10 dB |

Generative upscalers add plausible detail that pixel-fidelity metrics penalise; this says nothing yet about how real
gameplay looks after TikTok's re-encode. Real footage and visual comparison are needed before any default changes.
One 320×180 frame took 5.2 s on llvmpipe (CPU Vulkan), most of it start-up; GPU speed not measured here.

## Recording baseline (Kairos)

Not measured in this work (no Windows/GPU). Upstream states about 12% of one CPU core while recording 1440p60 on a
Core i9-13900K with an RTX 4070 Ti; this is upstream's claim, unverified here. The Shinji changes so far do not touch the
engine process's capture or encode paths.

## To measure on Windows (spec §74)

Idle CPU/GPU/RAM, peak RAM/VRAM, game FPS impact while recording, dropped frames, encoder load, preview playback FPS and
frame time, AI inference throughput, rendering duration for 10/15/30/60 s clips, temporary disk use. Compare against
unmodified Kairos 1.2.1 on the same PC and record any regression.

## Quality comparisons

`shinji-sqe compare <master> <candidate>` reports PSNR, SSIM, VMAF (when FFmpeg has libvmaf) and unique fps after aligning
size and frame rate. Retention-test results (TIKTOK_METHODS.md) will be recorded here per method version with the
upload route, date, checkpoint, device and verified delivered properties. **No retention results exist yet.**
