#Requires -Version 7
# SPDX-License-Identifier: GPL-2.0-or-later
<#
  Test-only Vulkan for a build machine without a graphics card (GitHub Actions): the Vulkan loader from conda-forge
  (SHA-256 pinned) and Mesa's software driver lavapipe (checked against GitHub's own digest of the release file), so the
  bundled AI workers start and run there. Users get vulkan-1.dll from their graphics driver; none of this is shipped.
  Writes VK_ICD_FILENAMES and SHINJI_TEST_VULKAN_DIR to $GITHUB_ENV (or prints them without it).
#>
param(
    [string]$Dir = (Join-Path ($env:RUNNER_TEMP ? $env:RUNNER_TEMP : [IO.Path]::GetTempPath()) 'vulkan'),
    [string]$LoaderUrl = 'https://conda.anaconda.org/conda-forge/win-64/libvulkan-loader-1.4.357.0-h477610d_2.conda',
    [string]$LoaderSha256 = '4b094443126c5fc38d200eb0ea335b67e64d966d7aa737bb3141217a787b0c73'
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Dir | Out-Null
Invoke-WebRequest $LoaderUrl -OutFile "$Dir\loader.conda"
$got = (Get-FileHash "$Dir\loader.conda" -Algorithm SHA256).Hash
if ($got -ne $LoaderSha256) { throw "Vulkan loader package: SHA-256 $got, expected $LoaderSha256" }
Expand-Archive "$Dir\loader.conda" "$Dir\pkg" -Force   # .conda is a zip holding zstd tarballs
$tar = Get-ChildItem "$Dir\pkg" -Filter 'pkg-*.tar.zst' | Select-Object -First 1
& tar --zstd -xf $tar.FullName -C $Dir
$loader = Get-ChildItem $Dir -Recurse -Filter vulkan-1.dll | Select-Object -First 1
if (-not $loader) { throw 'vulkan-1.dll not found in the loader package' }

# GitHub's API allows few anonymous requests per build machine address: the job's own token lifts that limit.
$headers = @{ 'User-Agent' = 'shinji-ci' }
$token = $env:GITHUB_TOKEN ? $env:GITHUB_TOKEN : $env:GH_TOKEN
if ($token) { $headers['Authorization'] = "Bearer $token" }
$rel = Invoke-RestMethod https://api.github.com/repos/pal1000/mesa-dist-win/releases/latest -Headers $headers -MaximumRetryCount 3 -RetryIntervalSec 10
$asset = $rel.assets | Where-Object { $_.name -match 'release-msvc\.7z$' } | Select-Object -First 1
Invoke-WebRequest $asset.browser_download_url -OutFile "$Dir\mesa.7z"
if ($asset.digest -and ('sha256:' + (Get-FileHash "$Dir\mesa.7z" -Algorithm SHA256).Hash.ToLower()) -ne $asset.digest) { throw 'Mesa download does not match its digest' }
& 7z x "$Dir\mesa.7z" "-o$Dir\mesa" -y | Out-Null
$icd = Get-ChildItem "$Dir\mesa\x64" -Filter 'lvp_icd*.json' | Select-Object -First 1
if (-not $icd) { throw 'lavapipe (lvp_icd*.json) not found in the Mesa package' }

$lines = "VK_ICD_FILENAMES=$($icd.FullName)", "SHINJI_TEST_VULKAN_DIR=$($loader.Directory.FullName)"
if ($env:GITHUB_ENV) { $lines | Add-Content $env:GITHUB_ENV } else { $lines | Write-Output }
"Mesa $($rel.tag_name), Vulkan loader $($loader.FullName)" | Write-Output
