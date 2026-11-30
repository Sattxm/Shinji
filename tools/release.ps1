#Requires -Version 7
<#
  Builds a Shinji release into releases\ (git-ignored, and the local update folder for testing):
  - Shinji-Setup.exe, the install wizard people download (Inno Setup 6, installer\Shinji.iss), which carries
    Shinji-win-Setup.exe, Velopack's one-click installer, and runs it into the folder chosen in the wizard;
  - the update files (full and delta packages, releases.win.json); the Visual C++ runtime is installed by the
    Setup only when the PC lacks it;
  - Shinji-<version>-source.zip, the release's complete source (the GPL), from the commit it is built from;
  - captions-runtime\shinji-captions-runtime-crispasr-0.8.55.zip, auto captions' engine, made once from
    third_party\crispasr\bin (tools\get-captions-engine.ps1 puts it there).
  - SHA256SUMS.txt, and release-notes-<version>.md: the notes with every file's SHA-256, for the release page.
  Nothing is uploaded: publishing is a separate step, run by hand.

  Signing (optional): with a code-signing certificate in Windows' certificate store (a .pfx imported, or a hardware
  token), pass its thumbprint as -SignThumbprint or in SHINJI_SIGN_THUMBPRINT. Shinji.exe, Shinji.dll, Velopack's
  Update.exe and Setup, and the install wizard are then signed with SHA-256 and timestamped (signtool from the Windows
  SDK), and the build stops if any of them is not validly signed. Without one the build is unsigned, as before. No
  certificate, key or password ever goes in the repository. Other projects' DLLs (-SignExclude) are never signed.
  GitHub Actions signs through SignPath instead (.github\workflows\release.yml): -SignTemplate hands Velopack a command
  (tools\ci\sign-files.ps1) and the build runs in phases: -Phase stage (libobs and the published Shinji), pack (vpk,
  run twice on the same stage: once to collect what it signs, once to put the signed files in), wizard (the install
  wizard, the source and captions zips), sums (the SHA-256 list and the page's notes). The default, all, does them all.

  The published Shinji carries no development tools (self-tests, measures, renders, the local update folder named in
  update-source.txt): the build stops if its Shinji.dll still does, and the published Shinji.exe is run once, hidden.
  -DevTools keeps them, for a local test package only (it can update from a local folder); never publish one.

  An important update: put these lines in its notes (GitHub's page does not show them). Shinji then shows a card on the
  Status page, says so every day until it is in (never over a game), downloads it by itself and puts it in at the next
  start (never during a recording). The summary lines are the card's, one set per language (others get the notes' first
  points); "|" between lines:
    <!-- important -->
    <!-- summary.ar: إصلاح الشاشة السوداء | التسجيل أخف -->
    <!-- summary.en: Black screen fix | Lighter recording -->
#>
param(
    [string]$PackId = 'Shinji',
    [string]$Version,
    [string]$Out = 'releases',
    [string]$ExpectedObs = '32.2.2',
    [string]$SignThumbprint = $env:SHINJI_SIGN_THUMBPRINT,
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [switch]$DevTools,
    [ValidateSet('all', 'stage', 'pack', 'wizard', 'sums')][string]$Phase = 'all',
    [string]$Obs = 'C:\Program Files\obs-studio',
    # The bundled tools built from pinned sources (tools\windows\build-ffmpeg.sh, build-ai-workers.sh): ffmpeg\ and ai\.
    # Required: a release without FFmpeg, RIFE and Real-ESRGAN inside is refused.
    [string]$Tools = '',
    [string]$SignTemplate,
    [string]$SignExclude = '(FFmpeg\.AutoGen|QRCoder|SharpGen\.Runtime(\.COM)?|Velopack|Vortice\.[A-Za-z0-9]+)\.dll$'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
# Auto captions' engine as CaptionRuntime pins it (AssetName, Files); this order makes the same zip again.
$captionsZip = 'shinji-captions-runtime-crispasr-0.8.55.zip'
$captionsFiles = 'crispasr.dll', 'ggml.dll', 'ggml-base.dll', 'ggml-cpu.dll', 'ggml-vulkan.dll', 'LICENSE', 'THIRD_PARTY_NOTICES.txt'
# The development tools a Shinji.dll carries: their texts, read as .NET keeps them (UTF-16, at either byte alignment).
function DevMarks([byte[]]$dll) {
    @(foreach ($at in 0, 1) {
        $text = [Text.Encoding]::Unicode.GetString($dll, $at, $dll.Length - $at)
        'update-source.txt', 'SHINJI_SHOTS' | Where-Object { $text.Contains($_) }
    }) | Select-Object -Unique
}
# The source zip is made from the last commit: refuse a build that differs from it. A folder that is not a git checkout
# (the source downloaded as a zip, built with build.bat) makes no source zip: its source is the project page's.
$gitCheckout = (Test-Path (Join-Path $repo '.git')) -and [bool](Get-Command git -ErrorAction SilentlyContinue)
if ($gitCheckout) {
    if (git -C $repo status --porcelain --untracked-files=no) { throw 'Commit your changes first: the source zip must match the build' }
    # An untracked file in what the build reads would be built in but missing from the source zip (ignored files stay out).
    if (git -C $repo status --porcelain --untracked-files=all -- src installer licenses LICENSE THIRD-PARTY-NOTICES.md) { throw 'Commit or remove the untracked files in src, installer or licenses: the source zip must match the build' }
} else {
    Write-Warning 'Not a git checkout: no source zip is made (publish only builds made from a git checkout).'
}
[xml]$proj = Get-Content (Join-Path $repo 'src\Shinji\Shinji.csproj')
if (-not $Version) { $Version = $proj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1 }
$notes = Join-Path $repo "docs\release-notes\$Version.md"
if (-not (Test-Path $notes)) { throw "Write the release notes first: docs\release-notes\$Version.md" }
if ($Phase -in 'all', 'stage') {
    $important = [bool](Select-String -Path $notes -Pattern '<!--\s*important\s*-->' -Quiet)
    Write-Host ("Important update: " + ($important ? 'yes (a Status card, daily notice, installs itself at the next start)' : 'no (one notice and the update bar)'))
    # The update cards say what is new in a language only with its own summary line (one per App\Lang file).
    $notesText = Get-Content $notes -Raw
    $missing = @(Get-ChildItem (Join-Path $repo 'src\Shinji\App\Lang') -Filter *.json | ForEach-Object BaseName |
        Where-Object { $notesText -notmatch "<!--\s*summary\.$([regex]::Escape($_))\s*:" })
    if ($missing) { Write-Warning "The notes have no <!-- summary.<lang>: ... --> line for: $($missing -join ', '). The update cards get no summary of their own in those languages." }
}
$out = if ([IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $repo $Out }
$captions = Join-Path $out "captions-runtime\$captionsZip"
$vpk = (Get-Command vpk -ErrorAction SilentlyContinue)?.Source ?? (Join-Path $env:USERPROFILE '.dotnet\tools\vpk.exe')
if (($Phase -in 'all', 'pack') -and -not (Test-Path $vpk)) { throw 'vpk not found: dotnet tool install -g vpk --version 1.2.161' }

# Signing, when a certificate is named (see above); checked before the long build starts.
$signParams = $null
if ($SignTemplate) {
    if ($SignThumbprint) { throw 'Pass -SignTemplate or a thumbprint, not both' }
} elseif ($SignThumbprint) {
    $SignThumbprint = $SignThumbprint -replace '\s', ''
    $cert = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My | Where-Object Thumbprint -eq $SignThumbprint | Select-Object -First 1
    if (-not $cert) { throw "No certificate with thumbprint $SignThumbprint in the CurrentUser or LocalMachine store" }
    if (-not $cert.HasPrivateKey) { throw "The certificate $SignThumbprint has no private key on this PC" }
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Directory.Parent.Name } -ErrorAction SilentlyContinue | Select-Object -Last 1
    if (-not $signtool) { throw 'signtool not found: install the Windows SDK (signing tools)' }
    $signParams = "/sha1 $SignThumbprint /fd sha256 /tr $TimestampUrl /td sha256"
    Write-Host "Signing with $($cert.Subject) (until $($cert.NotAfter.ToString('yyyy-MM-dd')))"
} elseif ($Phase -eq 'all') {
    Write-Warning 'Unsigned build (no -SignThumbprint or SHINJI_SIGN_THUMBPRINT): Windows will name no publisher.'
}

# The program, in one folder: libobs from the installed OBS (read only), then Shinji with .NET inside.
$stage = Join-Path $repo "dist\stage-$PackId-$Version"
if ($Phase -in 'all', 'stage') {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    & (Join-Path $PSScriptRoot 'stage-runtime.ps1') -Dest $stage -Obs $Obs | Write-Output
    $obsVersion = (Get-Content (Join-Path $stage 'libobs-version.txt')).Trim()
    if ($obsVersion -ne $ExpectedObs) { throw "Installed OBS is $obsVersion, expected $ExpectedObs (pass -ExpectedObs after re-testing)" }    # No ReadyToRun (-p:PublishReadyToRun=true): measured 2026-11-10, 5 alternating runs, the window drew only 11 % sooner
    # (963 -> 853 ms, +6 MB); it is kept only from 15 % on.
    dotnet publish (Join-Path $repo 'src\Shinji') -c Release -o $stage --self-contained true "-p:Version=$Version" `
        "-p:ShinjiDevTools=$($DevTools.IsPresent)" --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
    # Debug symbols and import libraries are only for developers.
    Get-ChildItem $stage -File | Where-Object { $_.Extension -in '.pdb', '.lib', '.xml' } | Remove-Item
    # No development tools in what people install.
    $devMarks = DevMarks ([IO.File]::ReadAllBytes((Join-Path $stage 'Shinji.dll')))
    if ($DevTools) { Write-Warning 'A development package (-DevTools): self-tests, renders and the local update folder are in it. Never publish it.' }
    elseif ($devMarks) { throw "Shinji.dll carries development tools ($($devMarks -join ', ')): publish without -p:ShinjiDevTools=true" }
    # The published Shinji.exe loads and runs: one command to a pipe no engine holds, hidden and below normal.
    $smoke = Join-Path ([IO.Path]::GetTempPath()) "shinji-release-check-$Version.txt"
    $env:SHINJI_PIPE = 'ShinjiReleaseCheck'
    try { & (Join-Path $PSScriptRoot 'run-hidden.ps1') -Exe (Join-Path $stage 'Shinji.exe') -Arguments '--send', 'status' -Out $smoke -TimeoutSec 60 }
    finally { Remove-Item Env:SHINJI_PIPE -ErrorAction SilentlyContinue }
    if ($LASTEXITCODE -ne 0) { throw "The published Shinji.exe did not run (exit $LASTEXITCODE): see $smoke" }
    Remove-Item $smoke -ErrorAction SilentlyContinue
    foreach ($f in 'LICENSE', 'THIRD-PARTY-NOTICES.md') { Copy-Item (Join-Path $repo $f) $stage }
    Copy-Item (Join-Path $repo 'licenses') $stage -Recurse

    # The Shinji Quality Engine's tools, beside the program where FfTools, RifeRuntime and RealEsrganRuntime look.
    $toolsDir = $Tools ? $Tools : (Join-Path $repo 'dist\windows-tools')
    $required = 'ffmpeg\ffmpeg.exe', 'ffmpeg\ffprobe.exe', 'ai\rife\rife-ncnn-vulkan.exe', 'ai\rife\models\rife-v4.6\flownet.param',
        'ai\realesrgan\realesrgan-ncnn-vulkan.exe', 'ai\realesrgan\models\realesrgan-x4plus.bin', 'ai\realesrgan\models\realesr-animevideov3-x2.param'
    $missing = @($required | Where-Object { -not (Test-Path (Join-Path $toolsDir $_)) })
    if ($missing) { throw "Bundled tools missing in ${toolsDir}: $($missing -join ', ') (build them with tools\windows\*.sh)" }
    Copy-Item (Join-Path $toolsDir 'ffmpeg') $stage -Recurse -Force
    # ai\ whole: the workers, their models, their licences and the build manifest (sources, commits, SHA-256).
    Copy-Item (Join-Path $toolsDir 'ai') $stage -Recurse -Force
    # Every bundled executable must start on this Windows (a missing DLL fails here, not on a user's PC).
    & (Join-Path $PSScriptRoot 'ci\check-bundle.ps1') -Stage $stage
    if ($LASTEXITCODE) { throw 'The bundled tools did not pass their checks' }
}

# The installer and the update files.
if ($Phase -in 'all', 'pack') {
    New-Item -ItemType Directory -Force $out | Out-Null
    # Velopack signs what is not signed yet (Shinji.exe, Shinji.dll, Update.exe, its Setup) before packing, other
    # projects' DLLs excepted.
    $signArgs = $signParams ? @('--signParams', $signParams) : $SignTemplate ? @('--signTemplate', $SignTemplate) : @()
    if ($signArgs) { $signArgs += '--signExclude', $SignExclude }
    & $vpk pack --packId $PackId --packVersion $Version --packDir $stage --mainExe Shinji.exe --packTitle $PackId --packAuthors Shinji `
        --icon (Join-Path $repo 'src\Shinji\app.ico') --shortcuts StartMenuRoot --framework vcredist145-x64 --releaseNotes $notes --outputDir $out @signArgs
    if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed' }
    # The release page carries the Setup only: no portable zip.
    Get-ChildItem $out -Filter "$PackId-win-Portable.zip" | Remove-Item
}

if ($Phase -in 'all', 'wizard') {
    # The install wizard around Velopack's Setup: what the release page offers.
    $iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe" |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup --scope user' }
    # Microsoft's full Visual C++ runtime installer, which the wizard runs only on a PC without it (git-ignored: Microsoft's
    # file, about 25 MB). Get it once from https://aka.ms/vc14/vc_redist.x64.exe into installer\redist.
    $vcRedist = Join-Path $repo 'installer\redist\vc_redist.x64.exe'
    if (-not (Test-Path $vcRedist)) { throw "Put Microsoft's vc_redist.x64.exe in installer\redist (https://aka.ms/vc14/vc_redist.x64.exe)" }
    $vcSign = Get-AuthenticodeSignature $vcRedist
    if ($vcSign.Status -ne 'Valid' -or $vcSign.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { throw "installer\redist\vc_redist.x64.exe is not signed by Microsoft" }
    $vcVersion = [version](Get-Item $vcRedist).VersionInfo.ProductVersion
    if ($vcVersion -lt [version]'14.50') { throw "installer\redist\vc_redist.x64.exe is ${vcVersion}: Shinji needs 14.50 or newer" }
    if ((Get-Item $vcRedist).Length -lt 10MB) { throw 'installer\redist\vc_redist.x64.exe is the small web installer: use the full one' }
    Write-Host "Visual C++ runtime in the wizard: $vcVersion (installed only where it is missing)"
    & $iscc /Qp "/DAppVersion=$Version" "/DPackId=$PackId" "/DOutDir=$out" (Join-Path $repo 'installer\Shinji.iss')
    if ($LASTEXITCODE -ne 0) { throw 'the install wizard did not build' }
    $wizard = Join-Path $out "$PackId-Setup.exe"
    if ($signParams) {
        & $signtool.FullName sign $signParams.Split(' ') $wizard
        if ($LASTEXITCODE -ne 0) { throw 'signing the install wizard failed' }
        # Shinji.exe and Shinji.dll as the update package carries them.
        $check = Join-Path ([IO.Path]::GetTempPath()) "shinji-signcheck-$Version"
        if (Test-Path $check) { Remove-Item $check -Recurse -Force }
        New-Item -ItemType Directory $check | Out-Null
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $package = [IO.Compression.ZipFile]::OpenRead((Join-Path $out "$PackId-$Version-full.nupkg"))
        foreach ($name in 'Shinji.exe', 'Shinji.dll') {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($package.GetEntry("lib/app/$name"), (Join-Path $check $name))
        }
        $package.Dispose()
        foreach ($file in $wizard, (Join-Path $out "$PackId-win-Setup.exe"), (Join-Path $check 'Shinji.exe'), (Join-Path $check 'Shinji.dll')) {
            $sign = Get-AuthenticodeSignature $file
            if ($sign.Status -ne 'Valid' -or $sign.SignerCertificate.Thumbprint -ne $SignThumbprint) { throw "$file is not signed with the certificate ($($sign.Status))" }
        }
        Remove-Item $check -Recurse -Force
        Write-Host 'Signed: the install wizard, Velopack''s Setup, Shinji.exe and Shinji.dll'
    }

    if ($PackId -eq 'Shinji' -and $gitCheckout) {
        # The GPL: this release's complete source, from the commit it was built from.
        $source = Join-Path $out "Shinji-$Version-source.zip"
        if (Test-Path $source) { Remove-Item $source }
        git -C $repo archive --format=zip --prefix="Shinji-$Version-source/" -o $source HEAD
        if ($LASTEXITCODE -ne 0) { throw 'git archive failed' }
    }

    # Auto captions' engine, downloaded on first use (made once: its size and fingerprint are pinned in CaptionRuntime).
    if (-not (Test-Path $captions)) {
        New-Item -ItemType Directory -Force (Split-Path $captions) | Out-Null
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::Open($captions, 'Create')
        foreach ($file in $captionsFiles) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $repo "third_party\crispasr\bin\$file"), $file, 'SmallestSize')
        }
        $zip.Dispose()
        Write-Warning "Made ${captions}: pin its size and SHA-256 in CaptionRuntime if it changed."
    }
}

if ($Phase -in 'all', 'sums') {
    # The package as it goes out, whichever run staged it: a stage made with -DevTools never reaches the page.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $package = [IO.Compression.ZipFile]::OpenRead((Join-Path $out "$PackId-$Version-full.nupkg"))
    try {
        $copy = [IO.MemoryStream]::new()
        $entry = $package.GetEntry('lib/app/Shinji.dll').Open()
        try { $entry.CopyTo($copy) } finally { $entry.Dispose() }
    } finally { $package.Dispose() }
    $devMarks = DevMarks $copy.ToArray()
    if ($DevTools) { Write-Warning 'A development package (-DevTools): never publish it.' }
    elseif ($devMarks) { throw "$PackId-$Version-full.nupkg carries development tools ($($devMarks -join ', ')): stage it again without -DevTools" }
    # The captions zip as CaptionRuntime pins it: one made again differently would be refused by every Shinji.
    $pins = Get-Content (Join-Path $repo 'src\Shinji\Engine\Captions\CaptionRuntime.cs') -Raw
    $pinName = 'shinji-captions-runtime-' + [regex]::Match($pins, 'const string Engine = "([^"]+)"').Groups[1].Value + '.zip'
    $pinBytes = [long]([regex]::Match($pins, 'const long Bytes = ([\d_]+);').Groups[1].Value -replace '_', '')
    $pinSha = [regex]::Match($pins, 'const string Sha256 = "([0-9a-f]{64})"').Groups[1].Value
    if ($pinName -ne $captionsZip) { throw "CaptionRuntime asks for $pinName, this script makes $captionsZip" }
    if ((Get-Item $captions).Length -ne $pinBytes -or (Get-FileHash $captions -Algorithm SHA256).Hash -ne $pinSha) {
        throw "$captions is not the zip CaptionRuntime pins ($pinBytes bytes, SHA-256 $pinSha): pin the new one there, or bring back the old"
    }
    # This version's files only: the folder keeps earlier versions' packages and source zips (releases.win.json lists them all).
    $versioned = '^' + [regex]::Escape($PackId) + '-\d'
    $mine = '^(' + [regex]::Escape("$PackId-$Version-") + '(full|delta)\.nupkg|' + [regex]::Escape("Shinji-$Version-source.zip") + ')$'
    $released = @(Get-ChildItem $out -File | Where-Object {
        ($_.Name -like "$PackId-*" -and ($_.Name -notmatch $versioned -or $_.Name -match $mine)) -or $_.Name -like 'releases.*' -or $_.Name -like 'assets.*' }) +
        @(Get-Item $captions)
    $released | ForEach-Object { '{0,-48} {1,8:N1} MB' -f $_.Name, ($_.Length / 1MB) }

    # Fingerprints, so anyone can check a download (Get-FileHash <file>): a file for the page, and the notes with them.
    $sums = $released | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
    Set-Content (Join-Path $out 'SHA256SUMS.txt') $sums -Encoding utf8NoBOM
    $pageNotes = Join-Path $out "release-notes-$Version.md"
    Set-Content $pageNotes ((Get-Content $notes -Raw).TrimEnd() + "`n`n## SHA-256`n`n" + '```' + "`n" + ($sums -join "`n") + "`n" + '```' + "`n") -Encoding utf8NoBOM -NoNewline
    Write-Host "SHA-256 of every file: SHA256SUMS.txt; the release page's notes with them: $pageNotes"
}
