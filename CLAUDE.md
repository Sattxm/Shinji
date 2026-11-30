# Shinji — working rules

Shinji is a Windows desktop app for gameplay recording, enhancement and TikTok preparation. Full requirements:
**SHINJI_MASTER_SPEC.md** (the source of truth; never shorten or lose it). Read at the start of every session:
this file, DEVELOPMENT_PROGRESS.md, KNOWN_LIMITATIONS.md, `git status` / `git log`, TEST_RESULTS.md.

## Layout

- `src/Shinji/` — the app (C#/.NET 10, WPF, libobs 32.2.2 via P/Invoke). A modified Kairos 1.2.1; first commit is the
  unmodified upstream import. Engine process (tray, recording) + settings window process (`--settings`).
- `src/Shinji.Quality/` — the Shinji Quality Engine (net10.0, no Windows deps, no packages). Heavy work runs in
  ffmpeg/ffprobe child processes.
- `src/Shinji.Quality.Cli/` — `shinji-sqe`. `tests/Shinji.Quality.Tests/` — xUnit, real FFmpeg.
- `assets/branding/` — original SVG/ICO/PNG branding. `installer/` — Inno Setup + Velopack (inherited).

## Build and test

```bash
dotnet test tests/Shinji.Quality.Tests -c Release          # any OS with ffmpeg/ffprobe on PATH
dotnet build src/Shinji/Shinji.csproj -c Release -p:EnableWindowsTargeting=true   # Linux cross-build check
```
On Windows: `dotnet build Shinji.sln`; development builds include render tools (`Shinji.exe --render status out.png`).

## Non-negotiables

- Never fabricate results. Hardware-, Windows- or game-dependent behaviour not run is "needs manual verification".
- Never claim TikTok delivers a resolution, fps or bitrate because a local file has it.
- No deceptive container tricks (timescale rescale, ghost frames, decoy tracks, malformed boxes). See TIKTOK_METHODS.md.
- Never overwrite or modify source footage. Outputs: temp file → validate → promote, never over an existing file.
- Process execution with argument lists only (no shell strings). Validate paths.
- Recording reliability first; do not replace Kairos's engine without a measured reason.
- No mandatory accounts, cloud processing, telemetry. Downloads only with consent and SHA-256 pins.
- Do not touch AizenCoder or any unrelated project.
- Character artwork: only user-supplied local images; never generate, draw, download or commit copyrighted character art.
- Keep GPL notices: Shinji is GPL-2.0-or-later; do not copy GPL-3.0-only or unlicensed code without a licensing decision.
- Commit after each verified milestone; document limitations honestly.

## Conventions

- New files: `// SPDX-License-Identifier: GPL-2.0-or-later` header.
- Strings in `src/Shinji/App/Lang/*.json` (English fallback); add English and Arabic at least. Edit JSON by inserting
  text, not re-serialising (keeps `‎` escapes intact).
- Theme colours: seeds in `Settings/ThemePalette.cs`; never index `Seed.Overrides[...]` for keys a seed may not pin
  (use the derived palette).
- `Shinji.Quality` uses `System.Text.Encoding` fully qualified (its `Encoding` namespace shadows it).
