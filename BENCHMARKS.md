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
