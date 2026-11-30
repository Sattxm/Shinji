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

## Bundled tools (built from pinned sources, `ffmpeg\` and `ai\` beside Shinji.exe)

Built by `tools/windows/build-ffmpeg.sh` and `tools/windows/build-ai-workers.sh` (Linux, MinGW-w64 GCC 13 posix) as
**static** Windows x64 executables: they import only Windows' own DLLs (the AI workers also the graphics driver's
`vulkan-1.dll`); the scripts fail if anything else appears. Each build writes `BUILD-MANIFEST.txt` with every source URL,
commit and output SHA-256. CI (`.github/workflows/windows-tools.yml`) rebuilds them the same way.

| Component | Source (tag → commit) | Licence |
|---|---|---|
| FFmpeg | n9.1 → `74e4393595cf2b5857f0da925c4e0dd74ea306e5` | GPL-3.0-or-later as configured (`--enable-gpl --enable-version3`) |
| x264 | mirror/x264 `stable` → `31e19f92f00c7003fa115047ce50978bc98c3a0d` (8 + 10-bit) | GPL-2.0-or-later |
| x265 | 4.2 → `e444744c03978c1fb4e037168967020cf2648427` | GPL-2.0-or-later |
| SVT-AV1 | v4.3.1 → `462771f87694e959cc1d3f9addde23d7015662e3` | BSD-3-Clause-Clear + AOM patent licence |
| dav1d | 1.5.5 → `6c7bee685677fd997a431302be4fea8ea4017606` | BSD-2-Clause |
| zimg (zscale) | release-3.0.6 → `f819b14e8f39d1282400b0d9543e8ef73c1b2bbd` | WTFPL |
| libvmaf | v3.2.1 → `f85a853692a8c730d0270cd733c8bb30b5b93b7c` (built-in models) | BSD-2-Clause-Patent |
| Opus | v1.6.1 → `22244de5a79bd1d6d623c32e72bf1954b56235be` | BSD-3-Clause |
| zlib | v1.3.2 → `da607da739fa6047df13e66a2af6b8bec7c2a498` | zlib |
| nv-codec-headers (NVENC/NVDEC) | n12.1.14.0 → `1889e62e…` (drivers 531+; 13.x would refuse older drivers) | MIT |
| AMF headers | v1.5.3 → `57ee0cfb…` | MIT |
| libvpl (Quick Sync) | v2.17.0 → `d77f9195…` | MIT |
| rife-ncnn-vulkan | `a7532fc3…` (ncnn `b4ba207`, glslang `86ff4bc`, libwebp `5abb558`) | MIT (ncnn BSD-3-Clause) |
| realesrgan-ncnn-vulkan | `37026f49…` (ncnn `6125c9f`, glslang `4afd691`, libwebp `8ea8156`) | MIT |
| RIFE v4.6 model | in rife-ncnn-vulkan's tree | MIT |
| Real-ESRGAN models (x4plus, x4plus-anime, animevideov3 x2/x3/x4) | realesrgan-ncnn-py 2.0.0 (PyPI, BSD-3-Clause) carrying the official files; per-file SHA-256 in `tools/windows/realesrgan-models.sha256` | BSD-3-Clause |

Output hashes of the development build (2026-11-30): ffmpeg.exe `547f82b2…`, ffprobe.exe `74c2d9d8…`,
rife-ncnn-vulkan.exe `d670db9f…`, realesrgan-ncnn-vulkan.exe `ae05a741…` (the CI build records its own).

### Runtime pieces installed by the build machine

| Component | Pin | Where |
|---|---|---|
| libobs + plugins (OBS Studio 32.2.2) | `OBS-Studio-32.2.2-Windows-x64.zip` SHA-256 `4d6e40e3ab155f56b30de517380566a206d74b63cdf5ad49aa596924768f97e1`, every file checked as signed by OBS Project | installer and portable zip |
| Microsoft Visual C++ runtime | `vc_redist.x64.exe` from aka.ms, checked by signature/version (installer); app-local DLLs from conda-forge `vc14_runtime-14.52.37029-hfcedb63_45` SHA-256 `fc567585…` (portable zip only) | installer / portable |
| Vulkan loader + Mesa lavapipe | conda-forge `libvulkan-loader-1.4.357.0-h477610d_2` SHA-256 `4b094443…`; Mesa from pal1000/mesa-dist-win (GitHub digest) | **test only** on the build machine, never shipped |

## Captions (downloaded on first use, after consent; inherited)

| Component | Pin | Licence |
|---|---|---|
| CrispASR 0.8.55 Windows Vulkan build | asset `kairos-captions-runtime-crispasr-0.8.55.zip`, 22,179,341 bytes, SHA-256 `bffb983c2547196c13cb273c9071786d73a55c5d2192af939799aebd3353f91f`, from the **upstream Kairos release** `captions-runtime-crispasr-0.8.55` | MIT |
| Whisper large-v3-turbo q5_0 | huggingface ggerganov/whisper.cpp rev `5359861c…` (SHA-256 checked) | MIT |
| Cohere Transcribe Arabic q8_0 | huggingface cstr/… rev `dfd6d279…` (SHA-256 checked) | Apache-2.0 |

The captions engine is still fetched from the upstream project's release because Shinji has no releases yet; it is
pinned by size and SHA-256. Mirror it on Shinji's own release page before public distribution.

## AI enhancement (details)

| Component | Pin | Licence | Notes |
|---|---|---|---|
| realesrgan-ncnn-vulkan | source `37026f4` (or release v0.2.5.0) | MIT | Executable worker; models (realesrgan-x4plus, realesr-animevideov3) from the official release, BSD-3-Clause, SHA-256 to record |
| rife-ncnn-vulkan | source `a7532fc3f9f8f008cd6eecd6f2ffe2a9698e0cf7`, submodules ncnn `b4ba207`, glslang `86ff4bc`, libwebp `5abb558` | MIT (ncnn BSD-3-Clause) | **Built from source and run** in development (CMake, Vulkan headers 1.3.275, glslang 15.1). Models v4 / v4.6 are in its git tree. Found via `SHINJI_RIFE_EXE` / `SHINJI_RIFE_MODELS` or `ai\rife` beside the program |
| ncnn | as submodule of the above | BSD-3-Clause | |

Each model package must list source URL, version, size, SHA-256, licence and installation status before shipping.

## Not used

PyTorch, CUDA Toolkit, Python and Git are never required on a user's PC. No Electron/Chromium UI or local web server
(WebView2 is used only by the inherited share panel, from the Windows runtime, not redistributed).
