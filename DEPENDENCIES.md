# Dependencies

Pinned versions. Nothing is downloaded at run time except what the user explicitly agrees to (captions engine and
models, future AI model packages), each checked by SHA-256 before use.

## Build

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.0.x (verified with 10.0.115) | `dotnet build Shinji.sln`; on Linux add `-p:EnableWindowsTargeting=true` |
| Inno Setup | 6.x | `installer/Shinji.iss` (inherited) |
| Velopack `vpk` | 1.2.161 | `tools/release.ps1` (inherited) |

## Application (NuGet, from `src/Shinji/Shinji.csproj`, inherited from Kairos 1.2.1)

| Package | Version | Licence |
|---|---|---|
| FFmpeg.AutoGen | 8.1.0 | MIT |
| Microsoft.ML.OnnxRuntime | 1.30.0 | MIT |
| Microsoft.Web.WebView2 | 1.0.4258.31 | BSD-3-Clause (Microsoft) |
| QRCoder | 1.6.0 | MIT |
| Vortice.Direct3D11 / DXGI / D3DCompiler | 3.8.3 | MIT |
| Velopack | 1.2.161 | MIT |

`src/Shinji.Quality` has **no package dependencies**. Tests use Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3,
xunit.runner.visualstudio 3.1.4 (test only, not shipped).

## Native runtime (bundled by the release scripts, inherited)

| Component | Version | Licence | Source |
|---|---|---|---|
| libobs + plugins (win-capture, win-wasapi, obs-nvenc, obs-ffmpeg, obs-qsv11, obs-x264, win-dshow, obs-filters) | OBS Studio 32.2.2 | GPL-2.0-or-later | obsproject/obs-studio tag 32.2.2 (`tools/stage-runtime.ps1`) |
| FFmpeg libraries (OBS dependency build) | as shipped with OBS 32.2.2 | LGPL/GPL | OBS deps |
| Visual C++ runtime | 14.50+ | Microsoft redistributable | installed by Setup only when missing |

## Shinji Quality Engine tools (to bundle)

| Component | Version | Licence | Status |
|---|---|---|---|
| `ffmpeg.exe`, `ffprobe.exe` (GPL build with libx264, libx265, libsvtav1, libzimg, libvmaf, NVENC/AMF/QSV) | to pin: a 7.1 or 8.x release build | GPL (LGPL code with GPL parts) | **To do:** add `tools/get-ffmpeg.ps1` that fetches one pinned build, checks its SHA-256 and records URL, version and hash here. Development on Linux used the distribution's FFmpeg 6.1.1. |

## Captions (downloaded on first use, after consent; inherited)

| Component | Pin | Licence |
|---|---|---|
| CrispASR 0.8.55 Windows Vulkan build | asset `kairos-captions-runtime-crispasr-0.8.55.zip`, 22,179,341 bytes, SHA-256 `bffb983c2547196c13cb273c9071786d73a55c5d2192af939799aebd3353f91f`, from the **upstream Kairos release** `captions-runtime-crispasr-0.8.55` | MIT |
| Whisper large-v3-turbo q5_0 | huggingface ggerganov/whisper.cpp rev `5359861c…` (SHA-256 checked) | MIT |
| Cohere Transcribe Arabic q8_0 | huggingface cstr/… rev `dfd6d279…` (SHA-256 checked) | Apache-2.0 |

The captions engine is still fetched from the upstream project's release because Shinji has no releases yet; it is
pinned by size and SHA-256. Mirror it on Shinji's own release page before public distribution.

## AI enhancement (milestone 4, planned)

| Component | Pin | Licence | Notes |
|---|---|---|---|
| realesrgan-ncnn-vulkan | source `37026f4` (or release v0.2.5.0) | MIT | Executable worker; models (realesrgan-x4plus, realesr-animevideov3) from the official release, BSD-3-Clause, SHA-256 to record |
| rife-ncnn-vulkan | source `a7532fc3f9f8f008cd6eecd6f2ffe2a9698e0cf7`, submodules ncnn `b4ba207`, glslang `86ff4bc`, libwebp `5abb558` | MIT (ncnn BSD-3-Clause) | **Built from source and run** in development (CMake, Vulkan headers 1.3.275, glslang 15.1). Models v4 / v4.6 are in its git tree. Found via `SHINJI_RIFE_EXE` / `SHINJI_RIFE_MODELS` or `ai\rife` beside the program |
| ncnn | as submodule of the above | BSD-3-Clause | |

Each model package must list source URL, version, size, SHA-256, licence and installation status before shipping.

## Not used

PyTorch, CUDA Toolkit, Python and Git are never required on a user's PC. No Electron/Chromium UI or local web server
(WebView2 is used only by the inherited share panel, from the Windows runtime, not redistributed).
