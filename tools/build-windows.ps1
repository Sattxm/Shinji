# SPDX-License-Identifier: GPL-2.0-or-later
<#
  What build.bat does: builds Shinji on this PC as a portable folder, output\Shinji (open Shinji.exe there; nothing is
  installed), and a zip of it, with everything inside (the OBS recording engine, FFmpeg, RIFE, Real-ESRGAN and their
  models, Microsoft's Visual C++ runtime copied from this PC). -Installer also makes releases\Shinji-Setup.exe.
  Runs in Windows PowerShell 5.1, which every Windows 10 and 11 has, and brings the rest into .build-tools\ (nothing is
  installed for the whole PC except Inno Setup for this user, when it is missing):
    - the .NET 10 SDK (Microsoft's dotnet-install.ps1, its signature checked), unless one is installed;
    - PowerShell 7 as a .NET tool from NuGet, at a fixed version;
    - with -Installer only: vpk (Velopack) from NuGet and Inno Setup 6 (winget, else its signed installer), unless installed;
    - OBS Studio 32.2.2's own release (its SHA-256 pinned; tools\release.ps1 checks every file is signed by OBS Project);
    - auto captions' engine (SHA-256 pinned) and Microsoft's vc_redist.x64.exe (release.ps1 checks Microsoft's signature);
    - FFmpeg, RIFE and Real-ESRGAN built from pinned sources by the project's GitHub build (tools\windows\*.sh), from its
      latest release, checked against that release's SHA256SUMS.txt (-Tools: a folder of your own instead).
  Then tools\release.ps1 builds and checks (every bundled program is started once). Usage:
    build.bat [-Installer] [-Tools <folder with ffmpeg\ and ai\>] [-Repo owner/name] [-CI]
#>
param(
    # The GitHub project whose latest release carries Shinji-windows-tools.zip (default: this checkout's origin).
    [string]$Repo = '',
    # A folder with ffmpeg\ and ai\ already (tools\windows\*.sh output) instead of the release's.
    [string]$Tools = '',
    # Also make the installer (releases\Shinji-Setup.exe): needs Velopack and Inno Setup as well.
    [switch]$Installer,
    # No question at the end (a build machine).
    [switch]$CI
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Windows PowerShell downloads many times slower while it draws a progress bar
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$root = Split-Path $PSScriptRoot
$cache = Join-Path $root '.build-tools'
New-Item -ItemType Directory -Force $cache | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Step([string]$text) { Write-Host ''; Write-Host "== $text" -ForegroundColor Cyan }
function Download([string]$url, [string]$file) {
    Write-Host "   downloading $url"
    $part = "$file.part"
    Invoke-WebRequest -Uri $url -OutFile $part -UseBasicParsing
    Move-Item $part $file -Force
}
function Get-Pinned([string]$url, [string]$file, [string]$sha) {
    if ((Test-Path $file) -and (Get-FileHash $file -Algorithm SHA256).Hash -eq $sha) { Write-Host "   have $(Split-Path $file -Leaf)"; return }
    New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null
    Download $url $file
    $got = (Get-FileHash $file -Algorithm SHA256).Hash
    if ($got -ne $sha) { Remove-Item $file; throw "$(Split-Path $file -Leaf) does not match its pinned SHA-256 (got $got, expected $sha)" }
}
function Native([string]$exe, [string[]]$arguments) {
    # A program's output lines; never stops this script for what the program writes to its error stream.
    $before = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $exe @arguments 2>$null } catch { @() } finally { $ErrorActionPreference = $before }
}

Write-Host 'Shinji: building Shinji for Windows. The first time takes about 15 to 30 minutes.' -ForegroundColor Green
if (-not [Environment]::Is64BitOperatingSystem) { throw 'Shinji needs 64-bit Windows.' }
if ([Environment]::OSVersion.Version.Build -lt 19041) { throw 'Shinji needs Windows 10 version 2004 (build 19041) or newer.' }
$qualifier = Split-Path $root -Qualifier
$free = (Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$qualifier'").FreeSpace
if ($free -and $free -lt 15GB) { throw ("The build needs about 15 GB free on {0} ({1:N1} GB free now)." -f $qualifier, ($free / 1GB)) }

# --- .NET 10 SDK -------------------------------------------------------------------------------------------------------
Step '.NET 10 SDK'
$dotnet = $null
$installed = Get-Command dotnet -ErrorAction SilentlyContinue
if ($installed -and (Native $installed.Source @('--list-sdks') | Where-Object { $_ -match '^10\.' })) {
    $dotnet = $installed.Source
    Write-Host "   using the installed SDK ($dotnet)"
} else {
    $dotnetDir = Join-Path $cache 'dotnet'
    $dotnet = Join-Path $dotnetDir 'dotnet.exe'
    if (-not ((Test-Path $dotnet) -and (Native $dotnet @('--list-sdks') | Where-Object { $_ -match '^10\.' }))) {
        $installer = Join-Path $cache 'dotnet-install.ps1'
        Download 'https://dot.net/v1/dotnet-install.ps1' $installer
        $signature = Get-AuthenticodeSignature $installer
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { throw 'dotnet-install.ps1 is not signed by Microsoft: stopped.' }
        & $installer -Channel 10.0 -InstallDir $dotnetDir -NoPath
        if (-not (Test-Path $dotnet)) { throw 'The .NET SDK did not install.' }
    }
    $env:DOTNET_ROOT = $dotnetDir
    $env:PATH = "$dotnetDir;$env:PATH"
}

# --- PowerShell 7 ---------------------------------------------------------------------------------------------------------
Step 'PowerShell 7'
$pwsh = $null
$installedPwsh = Get-Command pwsh -ErrorAction SilentlyContinue
if ($installedPwsh) {
    $v = Native $installedPwsh.Source @('-NoProfile', '-Command', '$PSVersionTable.PSVersion.Major') | Select-Object -Last 1
    if ([int]"0$v" -ge 7) { $pwsh = $installedPwsh.Source; Write-Host "   using the installed PowerShell ($pwsh)" }
}
if (-not $pwsh) {
    $pwshDir = Join-Path $cache 'pwsh'
    $pwsh = Join-Path $pwshDir 'pwsh.exe'
    if (-not (Test-Path $pwsh)) {
        & $dotnet tool install PowerShell --version 7.6.1 --tool-path $pwshDir
        if ($LASTEXITCODE) { throw 'PowerShell 7 did not install.' }
    }
}
if ($Installer) {
Step 'Velopack (vpk)'
$vpkDir = Join-Path $cache 'vpk'
if (-not (Test-Path (Join-Path $vpkDir 'vpk.exe'))) {
    & $dotnet tool install vpk --version 1.2.161 --tool-path $vpkDir
    if ($LASTEXITCODE) { throw 'vpk did not install.' }
}
$env:PATH = "$vpkDir;$env:PATH"

# --- Inno Setup 6 --------------------------------------------------------------------------------------------------------
Step 'Inno Setup 6'
function Find-Iscc {
    @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not (Find-Iscc)) {
    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if ($winget) {
        Native $winget.Source @('install', '--id', 'JRSoftware.InnoSetup', '--exact', '--scope', 'user', '--silent',
            '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity') | Out-Host
    }
    if (-not (Find-Iscc)) {
        $isSetup = Join-Path $cache 'innosetup.exe'
        Download 'https://jrsoftware.org/download.php/is.exe' $isSetup
        if ((Get-AuthenticodeSignature $isSetup).Status -ne 'Valid') { throw 'The Inno Setup installer is not validly signed: stopped.' }
        Start-Process -FilePath $isSetup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER' -Wait
    }
    if (-not (Find-Iscc)) { throw 'Inno Setup 6 did not install. Install it from https://jrsoftware.org/isdl.php and run build.bat again.' }
}
Write-Host "   $(Find-Iscc)"
}

# --- OBS's recording engine (libobs) ---------------------------------------------------------------------------------------
Step 'OBS Studio 32.2.2 (recording engine)'
$obsZip = Join-Path $cache 'OBS-Studio-32.2.2-Windows-x64.zip'
Get-Pinned 'https://github.com/obsproject/obs-studio/releases/download/32.2.2/OBS-Studio-32.2.2-Windows-x64.zip' $obsZip '4d6e40e3ab155f56b30de517380566a206d74b63cdf5ad49aa596924768f97e1'
$obsDir = Join-Path $cache 'obs'
$obsDll = Get-ChildItem $obsDir -Recurse -Filter obs.dll -ErrorAction SilentlyContinue | Where-Object { $_.Directory.Name -eq '64bit' } | Select-Object -First 1
if (-not $obsDll) {
    Expand-Archive $obsZip $obsDir -Force
    $obsDll = Get-ChildItem $obsDir -Recurse -Filter obs.dll | Where-Object { $_.Directory.Name -eq '64bit' } | Select-Object -First 1
}
$obsRoot = $obsDll.Directory.Parent.Parent.FullName

# --- Captions engine and the Visual C++ runtime (the installer carries them) -----------------------------------------------
if ($Installer) {
Step 'Auto captions engine and Microsoft Visual C++ runtime'
Get-Pinned 'https://github.com/BasilForge/Kairos/releases/download/captions-runtime-crispasr-0.8.55/kairos-captions-runtime-crispasr-0.8.55.zip' `
    (Join-Path $root 'releases\captions-runtime\shinji-captions-runtime-crispasr-0.8.55.zip') 'bffb983c2547196c13cb273c9071786d73a55c5d2192af939799aebd3353f91f'
$vcRedist = Join-Path $root 'installer\redist\vc_redist.x64.exe'
if (-not (Test-Path $vcRedist)) {
    New-Item -ItemType Directory -Force (Split-Path $vcRedist) | Out-Null
    Download 'https://aka.ms/vc14/vc_redist.x64.exe' $vcRedist
}
}

# --- FFmpeg, RIFE, Real-ESRGAN ----------------------------------------------------------------------------------------------
Step 'FFmpeg, RIFE and Real-ESRGAN'
if (-not $Tools) {
    $local = Join-Path $root 'dist\windows-tools'
    if (Test-Path (Join-Path $local 'ffmpeg\ffmpeg.exe')) { $Tools = $local; Write-Host "   using $local" }
}
if (-not $Tools) {
    if (-not $Repo) {
        $origin = ''
        if (Get-Command git -ErrorAction SilentlyContinue) { $origin = (Native 'git' @('-C', $root, 'remote', 'get-url', 'origin') | Select-Object -First 1) }
        if ($origin -match 'github\.com[:/]([^/]+)/([^/]+?)(\.git)?/?$') { $Repo = "$($Matches[1])/$($Matches[2])" } else { $Repo = 'Sattxm/Shinji' }
    }
    $Tools = Join-Path $cache 'windows-tools'
    $base = "https://github.com/$Repo/releases/latest/download"
    $sums = Join-Path $cache 'release-SHA256SUMS.txt'
    Download "$base/SHA256SUMS.txt" $sums
    $line = Get-Content $sums | Where-Object { $_ -match '\s\*?Shinji-windows-tools\.zip$' } | Select-Object -First 1
    if (-not $line) { throw "The latest release of $Repo has no Shinji-windows-tools.zip in its SHA256SUMS.txt." }
    $toolsZip = Join-Path $cache 'Shinji-windows-tools.zip'
    $toolsSha = ($line -split '\s+')[0]
    $fresh = -not ((Test-Path $toolsZip) -and (Get-FileHash $toolsZip -Algorithm SHA256).Hash -eq $toolsSha)
    Get-Pinned "$base/Shinji-windows-tools.zip" $toolsZip $toolsSha
    if ($fresh -or -not (Test-Path (Join-Path $Tools 'ffmpeg\ffmpeg.exe'))) {
        if (Test-Path $Tools) { Remove-Item $Tools -Recurse -Force }
        Expand-Archive $toolsZip $Tools -Force
    }
}
foreach ($need in 'ffmpeg\ffmpeg.exe', 'ai\rife\rife-ncnn-vulkan.exe', 'ai\realesrgan\realesrgan-ncnn-vulkan.exe') {
    if (-not (Test-Path (Join-Path $Tools $need))) { throw "$need is missing in $Tools" }
}

# --- Build -------------------------------------------------------------------------------------------------------------------
Step 'Building and checking Shinji (tools\release.ps1)'
$phase = 'stage'
if ($Installer) { $phase = 'all' }
& $pwsh -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'tools\release.ps1') -Obs $obsRoot -Tools $Tools -Phase $phase
if ($LASTEXITCODE) { throw "The build stopped (exit $LASTEXITCODE): the reason is in the messages above." }

# --- The portable folder ---------------------------------------------------------------------------------------------------
Step 'Making the portable folder'
$version = ([xml](Get-Content (Join-Path $root 'src\Shinji\Shinji.csproj'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$stage = Join-Path $root "dist\stage-Shinji-$version"
if (-not (Test-Path (Join-Path $stage 'Shinji.exe'))) { throw "The build made no $stage\Shinji.exe." }
$output = Join-Path $root 'output'
$app = Join-Path $output 'Shinji'
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
New-Item -ItemType Directory -Force $output | Out-Null
Copy-Item $stage $app -Recurse
# Microsoft's Visual C++ runtime beside the program (app-local, as its licence allows), from this PC's own copy, so the
# folder also runs on a PC without it. The recording engine needs 14.50 or newer.
$vcDlls = 'msvcp140.dll', 'msvcp140_1.dll', 'msvcp140_2.dll', 'msvcp140_atomic_wait.dll', 'vcruntime140.dll', 'vcruntime140_1.dll', 'concrt140.dll'
$system = Join-Path $env:SystemRoot 'System32'
$vcVersion = $null
$msvcp = Join-Path $system 'msvcp140.dll'
if (Test-Path $msvcp) { $vcVersion = [version](Get-Item $msvcp).VersionInfo.ProductVersion.Split(' ')[0] }
if ($vcVersion -and $vcVersion -ge [version]'14.50') {
    foreach ($dll in $vcDlls) { if (Test-Path (Join-Path $system $dll)) { Copy-Item (Join-Path $system $dll) $app -Force } }
    Write-Host "   Visual C++ runtime $vcVersion copied into the folder"
} else {
    Write-Warning ("This PC's Visual C++ runtime is {0}: Shinji needs 14.50 or newer. Install Microsoft's Visual C++ Redistributable (x64) from https://aka.ms/vc14/vc_redist.x64.exe, then run build.bat again." -f $(if ($vcVersion) { $vcVersion } else { 'missing' }))
    throw 'The portable folder needs the Visual C++ runtime 14.50 or newer.'
}
$zip = Join-Path $output "Shinji-$version-portable-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $app '*') -DestinationPath $zip

Write-Host ''
Write-Host "Done. Shinji is ready: $app\Shinji.exe" -ForegroundColor Green
Write-Host ("The same folder as a zip, to copy to another PC: {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB)) -ForegroundColor Green
if ($Installer) { Write-Host "The installer: $(Join-Path $root 'releases\Shinji-Setup.exe')" -ForegroundColor Green }
if (-not $CI) {
    $answer = Read-Host 'Start Shinji now? (Y/N)'
    if ($answer -match '^[Yy]') { Start-Process -FilePath (Join-Path $app 'Shinji.exe') -WorkingDirectory $app }
}
exit 0
