#Requires -Version 7
# SPDX-License-Identifier: GPL-2.0-or-later
<#
  Installs Shinji-Setup.exe silently and checks the installed Shinji the way a user gets it, with its usual settings:
  - the install wizard succeeds; the program, libobs, its plugins, FFmpeg, the AI workers and the licences are in the
    install folder; the Start menu shortcut and the Apps & features entry exist; every bundled tool starts;
  - the installed engine starts on its own (tray, no window) and keeps an instant replay of the screen;
  - saving the replay, a recording and a screenshot each make a file (commands sent as Shinji.exe --send does: the
    same path as the hotkeys and the tray);
  - each video has a video stream, the expected length, decodes without errors, and shows what was on the screen: a
    full-screen window of a known colour (magenta) with a moving white square is in front the whole time, so a black,
    empty or frozen capture fails.
  Writes <Out>\install-check.txt (one PASS/FAIL line per check) and copies the files made and Shinji's logs to <Out>.
  Exit 0 only if every check passed. For a build machine or a test PC only: it installs Shinji for this user.
  -Portable <zip> checks the portable package instead: extracted into a fresh folder (nothing installed, nothing run
  from the temporary folder) and started from there; the report is then portable-check.txt.
#>
param(
    [string]$Setup,
    [string]$Portable,
    [Parameter(Mandatory)][string]$Out,
    [string]$InstallDir = ''
)
if (-not $Setup -and -not $Portable) { throw 'Pass -Setup <Shinji-Setup.exe> or -Portable <portable zip>' }
if (-not $InstallDir) { $InstallDir = $Portable ? (Join-Path $env:USERPROFILE 'Shinji-portable') : (Join-Path $env:LOCALAPPDATA 'Shinji') }

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$report = Join-Path $Out ($Portable ? 'portable-check.txt' : 'install-check.txt')
Set-Content $report "== Shinji $($Portable ? 'portable package' : 'install') check $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') on $([Environment]::OSVersion.VersionString)" -Encoding utf8
$failed = [System.Collections.Generic.List[string]]::new()
function Note([string]$line) { Write-Host $line; Add-Content $report $line -Encoding utf8 }
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    Note ('{0} {1}{2}' -f ($ok ? 'PASS' : 'FAIL'), $name, ($detail ? " ($detail)" : ''))
    if (-not $ok) { $failed.Add($name) }
}
function Run([string]$exe, [string[]]$arguments, [int]$timeoutSec = 120) {
    $psi = [Diagnostics.ProcessStartInfo]::new($exe)
    foreach ($a in $arguments) { $psi.ArgumentList.Add($a) }
    $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $p = [Diagnostics.Process]::Start($psi)
    $o = $p.StandardOutput.ReadToEndAsync(); $e = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($timeoutSec * 1000)) { $p.Kill($true); return @{ Code = -1; Out = ''; Err = 'timed out' } }
    $p.WaitForExit()
    @{ Code = $p.ExitCode; Out = $o.Result; Err = $e.Result }
}

# --- Install (or extract the portable package) -------------------------------------------------------------------------
if ($Portable) {
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    Expand-Archive $Portable $InstallDir
    $exe = Get-Item (Join-Path $InstallDir 'Shinji.exe') -ErrorAction SilentlyContinue
    Check 'portable zip extracts with Shinji.exe at its top' ([bool]$exe) ($exe ? "$((Get-Item $Portable).Length / 1MB -as [int]) MB zip into $InstallDir" : "no Shinji.exe in $InstallDir")
    $vc = @('msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll' | Where-Object { -not (Test-Path (Join-Path $InstallDir $_)) })
    Check 'Visual C++ runtime inside the package' ($vc.Count -eq 0) ($vc ? "missing: $($vc -join ', ')" : 'app-local')
} else {
    $wizardLog = Join-Path $Out 'wizard.log'
    $wizard = Start-Process -FilePath $Setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/DIR=`"$InstallDir`"", "/LOG=`"$wizardLog`"" -PassThru -Wait
    Check 'install wizard (silent)' ($wizard.ExitCode -eq 0) "exit $($wizard.ExitCode)"
    $exe = Get-ChildItem $InstallDir -Recurse -Filter Shinji.exe -ErrorAction SilentlyContinue |
        Sort-Object { $_.Directory.Name -ne 'current' } | Select-Object -First 1
    Check 'Shinji.exe installed' ([bool]$exe) ($exe ? $exe.FullName : "nothing in $InstallDir")
}
if (-not $exe) { exit 1 }
$app = $exe.Directory.FullName
$expected = 'Shinji.dll', 'obs.dll', 'obs-ffmpeg-mux.exe', 'libobs-version.txt', 'obs-plugins\64bit\win-capture.dll', 'obs-plugins\64bit\obs-x264.dll',
    'data\libobs', 'ffmpeg\ffmpeg.exe', 'ffmpeg\ffprobe.exe', 'ai\rife\rife-ncnn-vulkan.exe', 'ai\realesrgan\realesrgan-ncnn-vulkan.exe',
    'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licenses'
$missing = @($expected | Where-Object { -not (Test-Path (Join-Path $app $_)) })
Check 'program files in the install folder' ($missing.Count -eq 0) ($missing ? "missing: $($missing -join ', ')" : "$((Get-ChildItem $app -Recurse -File).Count) files, libobs $((Get-Content (Join-Path $app 'libobs-version.txt')).Trim())")
if (-not $Portable) {
    $shortcut = Get-ChildItem (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs') -Recurse -Filter 'Shinji*.lnk' -ErrorAction SilentlyContinue | Select-Object -First 1
    Check 'Start menu shortcut' ([bool]$shortcut) ($shortcut ? $shortcut.FullName : 'none')
    $uninstall = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Shinji' -ErrorAction SilentlyContinue
    Check 'Apps & features entry' ([bool]$uninstall) ($uninstall ? "$($uninstall.DisplayName) $($uninstall.DisplayVersion)" : 'none')
}
& (Join-Path $PSScriptRoot 'check-bundle.ps1') -Stage $app
Check "bundled tools start from the $($Portable ? 'portable' : 'install') folder" ($LASTEXITCODE -eq 0)

$ffmpeg = Join-Path $app 'ffmpeg\ffmpeg.exe'
$ffprobe = Join-Path $app 'ffmpeg\ffprobe.exe'

# --- A screen with known content -------------------------------------------------------------------------------------
$screenScript = Join-Path $Out 'colour-window.ps1'
Set-Content $screenScript -Encoding utf8 -Value @'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = 'None'; $form.WindowState = 'Maximized'; $form.TopMost = $true; $form.ShowInTaskbar = $false
$form.BackColor = [System.Drawing.Color]::FromArgb(255, 0, 255)
$square = New-Object System.Windows.Forms.Panel
$square.Size = New-Object System.Drawing.Size(120, 120); $square.BackColor = [System.Drawing.Color]::White
$form.Controls.Add($square)
$script:tick = 0
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 100
$timer.Add_Tick({
    $script:tick++
    $w = [Math]::Max(1, $form.ClientSize.Width - 120); $h = [Math]::Max(1, $form.ClientSize.Height - 120)
    $square.Location = New-Object System.Drawing.Point((($script:tick * 37) % $w), (($script:tick * 23) % $h))
})
$timer.Start()
[System.Windows.Forms.Application]::Run($form)
'@
$screen = Start-Process pwsh -ArgumentList '-NoProfile', '-NonInteractive', '-File', "`"$screenScript`"" -PassThru
Start-Sleep 4

# --- The installed engine ----------------------------------------------------------------------------------------------
function Send([string]$command) {
    $r = Run $exe.FullName @('--send', $command) 30
    $text = $r.Out.Trim()
    if ($r.Code -ne 0 -or -not $text.StartsWith('{')) { return $null }
    try { $text | ConvertFrom-Json } catch { $null }
}
function WaitFor([scriptblock]$condition, [int]$seconds) {
    $until = (Get-Date).AddSeconds($seconds)
    do {
        $s = Send 'status'
        if ($s -and (& $condition $s)) { return $s }
        Start-Sleep 1
    } while ((Get-Date) -lt $until)
    Send 'status'
}
function Settled([string]$path) {
    # A file the engine still writes grows: wait until its size holds for two seconds.
    $last = -1
    for ($i = 0; $i -lt 30; $i++) {
        if (-not (Test-Path $path)) { Start-Sleep 1; continue }
        $now = (Get-Item $path).Length
        if ($now -gt 0 -and $now -eq $last) { return $true }
        $last = $now
        Start-Sleep 2
    }
    $false
}
function MeanColour([string]$file, [double]$at) {
    # One frame scaled to 32x18 RGB: the average colour and the raw pixels (to tell frames apart).
    $raw = Join-Path $Out ("frame-{0}.rgb" -f [guid]::NewGuid().ToString('N').Substring(0, 8))
    $r = Run $ffmpeg @('-v', 'error', '-y', '-ss', $at.ToString([Globalization.CultureInfo]::InvariantCulture), '-i', $file, '-frames:v', '1',
        '-vf', 'scale=32:18:flags=area', '-f', 'rawvideo', '-pix_fmt', 'rgb24', $raw)
    if ($r.Code -ne 0 -or -not (Test-Path $raw)) { return $null }
    $px = [IO.File]::ReadAllBytes($raw)
    Remove-Item $raw
    if ($px.Length -lt 3) { return $null }
    $sum = 0, 0, 0
    for ($i = 0; $i -lt $px.Length; $i += 3) { $sum[0] += $px[$i]; $sum[1] += $px[$i + 1]; $sum[2] += $px[$i + 2] }
    $n = $px.Length / 3
    @{ R = $sum[0] / $n; G = $sum[1] / $n; B = $sum[2] / $n; Pixels = $px }
}
function Difference($a, $b) {
    if (-not $a -or -not $b -or $a.Pixels.Length -ne $b.Pixels.Length) { return 0 }
    $d = 0
    for ($i = 0; $i -lt $a.Pixels.Length; $i++) { $d += [Math]::Abs([int]$a.Pixels[$i] - [int]$b.Pixels[$i]) }
    $d / $a.Pixels.Length
}
function Magenta($c) { $c -and $c.R -gt 150 -and $c.B -gt 150 -and $c.G -lt 100 }
function CheckVideo([string]$name, [string]$file, [double]$minSeconds) {
    if (-not $file -or -not (Test-Path $file)) { Check "$name file" $false 'no file'; return }
    $null = Settled $file
    Copy-Item $file $Out -Force
    $probe = Run $ffprobe @('-v', 'error', '-print_format', 'json', '-show_format', '-show_streams', $file)
    $info = $probe.Code -eq 0 ? ($probe.Out | ConvertFrom-Json) : $null
    $video = $info ? @($info.streams | Where-Object codec_type -eq 'video')[0] : $null
    $audio = $info ? @($info.streams | Where-Object codec_type -eq 'audio') : @()
    $seconds = $info ? [double]::Parse($info.format.duration, [Globalization.CultureInfo]::InvariantCulture) : 0
    Check "$name has a video stream" ([bool]$video) ($video ? "$($video.codec_name) $($video.width)x$($video.height) $($video.avg_frame_rate) fps, $($audio.Count) audio track(s), $([Math]::Round((Get-Item $file).Length / 1MB, 2)) MB, $(Split-Path $file -Leaf)" : $probe.Err.Trim())
    Check "$name length" ($seconds -ge $minSeconds) ("{0:F2} s, at least {1} s expected" -f $seconds, $minSeconds)
    $decode = Run $ffmpeg @('-v', 'error', '-i', $file, '-map', '0:v:0', '-f', 'null', '-') 300
    Check "$name decodes without errors" ($decode.Code -eq 0 -and -not $decode.Err.Trim()) ($decode.Err.Trim() -split "`n" | Select-Object -First 3 | Join-String -Separator ' / ')
    $times = @(0.25, 0.5, 0.75) | ForEach-Object { [Math]::Max(0.2, $seconds * $_) }
    $frames = @($times | ForEach-Object { MeanColour $file $_ })
    $colour = $frames[1]
    Check "$name shows the screen" (Magenta $colour) ($colour ? ('mean RGB {0:F0},{1:F0},{2:F0}; the screen is magenta (255,0,255)' -f $colour.R, $colour.G, $colour.B) : 'no frame')
    $moving = [Math]::Max((Difference $frames[0] $frames[1]), (Difference $frames[1] $frames[2]))
    Check "$name moves (not a frozen picture)" ($moving -gt 0.5) ('{0:F2} mean difference between frames' -f $moving)
}

$engine = Start-Process -FilePath $exe.FullName -ArgumentList '--background' -PassThru
$status = WaitFor { param($s) $s.engine.bufferActive } 180
Note "engine status: $($status | ConvertTo-Json -Compress -Depth 6)"
Check "$($Portable ? 'portable' : 'installed') engine starts and keeps an instant replay" ([bool]$status.engine.bufferActive) ($status ? "encoder $($status.engine.encoder), $($status.engine.width)x$($status.engine.height), $([Math]::Round($status.engine.fps, 1)) fps, version $($status.version), error: $($status.error)" : 'the engine did not answer')

if ($status.engine.bufferActive) {
    # A replay with some seconds in it.
    $status = WaitFor { param($s) $s.engine.bufferSeconds -ge 10 } 60
    $before = $status.lastClip
    $null = Send 'save'
    $status = WaitFor { param($s) $s.lastClip -and $s.lastClip -ne $before -and (Test-Path $s.lastClip) } 90
    $clip = $status.lastClip -ne $before ? $status.lastClip : $null
    Note "replay saved: $clip"
    CheckVideo 'replay clip' $clip 5

    # A recording of about six seconds.
    $recordStart = Get-Date
    $null = Send 'record'
    $status = WaitFor { param($s) $s.engine.recording } 30
    Check 'recording starts' ([bool]$status.engine.recording)
    Start-Sleep 6
    $status = Send 'status'
    $recSeconds = $status.engine.recordingSeconds
    $null = Send 'record'
    $status = WaitFor { param($s) -not $s.engine.recording } 60
    Check 'recording stops' (-not $status.engine.recording) ('{0:F1} s on the recording clock' -f $recSeconds)
    Start-Sleep 3
    $folder = $status.engine.clipsFolder
    $recording = Get-ChildItem $folder -Recurse -File -Include *.mp4, *.mkv, *.mov -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -gt $recordStart -and $_.FullName -ne $clip } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    Note "recording: $($recording.FullName) (clips folder $folder)"
    CheckVideo 'recording' $recording.FullName 4

    # A screenshot.
    $shotBefore = $status.lastShot
    $null = Send 'screenshot'
    $status = WaitFor { param($s) $s.lastShot -and $s.lastShot -ne $shotBefore -and (Test-Path $s.lastShot) } 30
    $shot = $status.lastShot -ne $shotBefore ? $status.lastShot : $null
    if ($shot) { $null = Settled $shot; Copy-Item $shot $Out -Force }
    $shotColour = $shot ? (MeanColour $shot 0) : $null
    Check 'screenshot shows the screen' (Magenta $shotColour) ($shotColour ? ('mean RGB {0:F0},{1:F0},{2:F0}, {3}' -f $shotColour.R, $shotColour.G, $shotColour.B, (Split-Path $shot -Leaf)) : 'no screenshot')
}

# --- Leave -------------------------------------------------------------------------------------------------------------
$null = Send 'exit'
if (-not $engine.WaitForExit(30000)) { Note 'engine did not exit within 30 s: stopped'; Stop-Process -Id $engine.Id -Force -ErrorAction SilentlyContinue }
Get-Process Shinji -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$InstallDir*" } | Stop-Process -Force -ErrorAction SilentlyContinue
Stop-Process -Id $screen.Id -Force -ErrorAction SilentlyContinue
$logs = Join-Path $env:APPDATA 'Shinji\logs'
if (Test-Path $logs) { Copy-Item $logs (Join-Path $Out 'engine-logs') -Recurse -Force }

$what = $Portable ? 'portable check' : 'install check'
Note ($failed.Count -eq 0 ? "== ${what}: every check passed" : "== ${what}: $($failed.Count) failed: $($failed -join '; ')")
exit ($failed.Count -eq 0 ? 0 : 1)
