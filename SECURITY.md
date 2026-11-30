# Security

## Reporting

Shinji has no public issue tracker yet. Until it does, report security problems privately to the repository owner. Do
not post exploit details publicly before a fix is available.

## What Shinji does to stay safe

- **Local only.** No account, no telemetry, no cloud processing. Network use is limited to downloads the user agrees to
  (captions engine and models, future AI model packages), each pinned by SHA-256 and refused if the hash differs.
- **No remote code.** Quality-method updates are data (JSON) validated against a schema; nothing downloaded is executed.
  Updates of the application itself are off until Shinji publishes signed releases.
- **Safe process execution.** FFmpeg/FFprobe and future AI workers are started with argument lists, never through a
  shell, so file names cannot become commands. Filter-graph paths are escaped.
- **Footage is never modified.** Sources are opened read-only. Outputs go to a temporary file, are validated, then moved
  into place without overwriting anything.
- **No credentials.** Shinji never asks for or stores TikTok passwords, never reads browser cookies, never bypasses
  CAPTCHA and never publishes without the user's explicit action.
- **Diagnostics** exclude passwords and tokens (inherited report tool).

## Verifying downloads

Only use builds from the project's own release page once one exists, and check the SHA-256 published with each release.
Never use Shinji builds from Discord servers, Telegram groups or file-sharing sites.
