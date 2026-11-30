# TikTok preparation methods

The Shinji Quality Engine (SQE) prepares videos with versioned **methods** (`src/Shinji.Quality/Methods/methods.json`).
A method is data: id, version, status, sources, parameters, validation, limitations and fallback. Nothing in a method
file is ever executed. Safe 60 is the permanent offline fallback; a methods update that drops it is refused.

> **What a method can and cannot prove.** Shinji validates every output locally (structure, fast start, codec, profile,
> size, pixel format, colour tags, measured frame rate, constant timing, audio, duration, full decode, and for Turbo the
> SHA-256 of the video packets). A locally valid file does **not** prove that TikTok keeps its resolution, frame rate or
> bitrate. TikTok transcodes uploads and chooses a rendition per viewer, device and connection. Only a controlled
> retention test (below) can show what viewers receive.

## Methods

| Id | Name | Status | What it does |
|---|---|---|---|
| `auto` | Auto Quality | stable local | Turbo when nothing changes the picture and the source is compatible; otherwise Safe 60, with the reasons listed |
| `turbo` | Turbo | stable local | Copies the original H.264/HEVC video unchanged into a fast-start MP4; converts audio only when needed; proves the copy by packet SHA-256 |
| `safe60` | Safe 60 | stable local | H.264 High (level from size × rate), 1080×1920 or the source framing, constant frame rate up to 60, CRF 18 capped at 20 Mbit/s, AAC-LC 192 kbit/s 48 kHz stereo, BT.709 limited, keyframe every 2 s, fast start. Prefers a working hardware encoder |
| `studio` | Studio | stable local | x264 `slow`, CRF 17 capped at 30 Mbit/s, adaptive quantisation mode 3 (dark-scene bias), Lanczos scaling, optional CAS sharpening and mild denoise, AAC 256 kbit/s |
| `max` | Maximum Quality | stable local | One decode, two encodes: an archive master (CRF 12, 1440p or 2160p only when the source is that large) and a delivery file downsampled from the same frames (CRF 16 capped at 35 Mbit/s) |
| `lab.hevc-1080p60` | Lab: HEVC 1080p60 | experimental | x265 CRF 19, `hvc1` tag, for retention tests against H.264 |
| `lab.1440p60` | Lab: 1440p60 H.264 | experimental | 1440×2560 delivery |
| `lab.cbr-50m` | Lab: 1080p CBR 50 Mbps | experimental | The community "upload spec" (constant 50 Mbit/s), kept only as a comparison arm |
| `lab.native-120` | Lab: native 120 fps | needs verification | A genuine constant 120 fps file (real frames, honest timing); above the 60 fps TikTok documents |

Experimental methods appear only in the Experimental Lab and always carry their limitations in the plan's warnings.

## Decisions every method makes the same way

- **Frame rate.** The source's own rate is kept, measured from packet timestamps (not only the container's nominal
  rate). It is never raised by repeating frames: asking for more fps than the source has is refused, with a pointer to
  RIFE interpolation. Above the method's cap (60), frames are either dropped evenly or **blended** (real temporal motion
  blur: 120 → 60 averages pairs, 240 → 60 averages four). Variable timing is made constant at the source rate.
- **Colour.** HDR (PQ or HLG) is tone mapped to SDR BT.709 with zscale (linearise, Hable, BT.709, limited) and then
  normalised to 8-bit 4:2:0. Full range is converted to limited. BT.601 is converted to BT.709. Untagged HD is treated
  as BT.709 and untagged SD as BT.601, and the plan says so. Every re-encoded output is tagged BT.709.
- **Audio.** TikTok plays one track. Shinji uses track 1, which in Shinji and OBS recordings is the full mix (the other
  tracks add up to it, so mixing them all would double the sound), unless another track is chosen.
- **Container.** MP4, index first (fast start), editing tags removed (`-map_metadata -1`), nothing false written.
- **Files.** Output goes to a temporary file beside the destination, is validated, and only then moved into place.
  An existing file is never overwritten (" (2)" is added). On failure or cancel the temporary file is deleted. Sources
  are never opened for writing.

## Values assumed from TikTok's documentation (needs verification)

The official pages (`developers.tiktok.com`, spec §16) could not be fetched from the development environment. These
values are what Shinji currently assumes. Each is a method parameter, so it can be corrected by a methods update.

| Item | Assumed | Used by | Status |
|---|---|---|---|
| Recommended container / codec | MP4 / H.264 (H.265 also listed) | all methods | needs verification |
| Frame rate range for API uploads | 23–60 fps | Safe 60 cap, plan warnings | needs verification |
| Picture size range | 360–4096 px per side | Turbo input check | needs verification |
| Maximum file size, duration | 4 GB, 10 min (API path) | warnings only | needs verification |
| Browser uploader behaviour | may differ from the API | — | not documented; measure by retention tests |

## Techniques investigated and deliberately not implemented

Several community tools change MP4 container structure so that it describes the video falsely, aiming to make TikTok's
ingest skip or soften its transcode. Shinji does not do this (spec §10, §62: no invalid files or misleading metadata).

| Technique | Where found | Why rejected |
|---|---|---|
| Timescale/duration rescale ("120 FPS method") | ut0ku/120fps-method; Toolkit `fps_patch.py` | Header timing no longer matches the sample table. **Measured:** a 240-frame 4.0 s clip patched 60→30 still declares 4.0 s but its samples are timed over 7.97 s |
| Ghost frames | Toolkit `ghost.py`; tk-optimize `trace` | Declared frame count inflated with samples pointing at one filler NAL |
| Decoy audio track | OQM `reference` profile | Cloned track with inflated tables pointing at existing bytes, to trigger a structural mismatch |
| Malformed trailing box | OQM `trailing-pad` | Appends an invalid `VOID` box so parsers stop |
| Unknown movie duration | OQM `mvhd-unknown-duration` | Declares an unknown duration for a file whose duration is known |

These stay listed in `methods.json` under `rejected` so the reasoning travels with the engine.

## Retention tests (how to find out what actually works)

Following the Open Quality Method's protocol (MIT):

1. Pick one source clip (start with 1080p60 SDR gameplay; test 4K, 120 fps and HDR separately).
2. Export controlled candidates from it with different methods (for example Safe 60, Studio, `lab.hevc-1080p60`,
   `lab.1440p60`). Keep everything else the same.
3. Upload each through the same route (official browser upload) with explicit consent. Shinji never publishes by itself.
4. Obtain the served copy legitimately (another account or device, or a native-resolution screen recording, which is a
   lower bound) at each checkpoint: after processing, 24 h, 72 h and 7 days.
5. Compare it with the master: `shinji-sqe compare master.mp4 served.mp4` (PSNR, SSIM, VMAF when available, unique fps).
6. Record method id and version, export settings, upload route and date, viewing device, delivered resolution, fps and
   bitrate where verified, and the observed quality. Unverified fields stay **Not verified**.

A method's status moves to `platform-tested` only with recorded evidence from such tests (BENCHMARKS.md).
