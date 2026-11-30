#Requires -Version 7
<#
  Checks the tools bundled in a staged Shinji (release.ps1 runs it; CI runs it on the installed copy too):
  every executable starts on this Windows (no missing DLL), FFmpeg has every encoder and filter the Shinji Quality
  Engine uses, and the AI workers answer. Exits 1 with the reasons when anything is missing.
#>
param([Parameter(Mandatory)][string]$Stage)

$ErrorActionPreference = 'Stop'
$failures = [System.Collections.Generic.List[string]]::new()
function Run([string]$exe, [string[]]$arguments) {
    $psi = [Diagnostics.ProcessStartInfo]::new($exe)
    foreach ($a in $arguments) { $psi.ArgumentList.Add($a) }
    $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $p = [Diagnostics.Process]::Start($psi)
    $out = $p.StandardOutput.ReadToEndAsync(); $err = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit(60000)) { $p.Kill($true); return @{ Code = -1; Text = 'timed out' } }
    @{ Code = $p.ExitCode; Text = $out.Result + $err.Result }
}
# 0xC0000135 STATUS_DLL_NOT_FOUND, 0xC000007B STATUS_INVALID_IMAGE_FORMAT, 0xC0000139 STATUS_ENTRYPOINT_NOT_FOUND
$loadFailures = -1073741515, -1073741701, -1073741511

$ff = Join-Path $Stage 'ffmpeg\ffmpeg.exe'
$fp = Join-Path $Stage 'ffmpeg\ffprobe.exe'
foreach ($exe in $ff, $fp) {
    $r = Run $exe @('-hide_banner', '-version')
    if ($r.Code -ne 0) { $failures.Add("$(Split-Path $exe -Leaf) does not start (exit $($r.Code))") }
}
$enc = (Run $ff @('-hide_banner', '-encoders')).Text
foreach ($e in 'libx264', 'libx265', 'libsvtav1', 'h264_nvenc', 'hevc_nvenc', 'av1_nvenc', 'h264_amf', 'hevc_amf', 'h264_qsv', 'hevc_qsv', 'h264_mf', 'aac') {
    if ($enc -notmatch "\s$e\s") { $failures.Add("FFmpeg lacks the encoder $e") }
}
$flt = (Run $ff @('-hide_banner', '-filters')).Text
foreach ($f in 'zscale', 'libvmaf', 'tonemap', 'cas', 'tmix', 'mpdecimate', 'boxblur', 'hqdn3d', 'lut3d', 'bwdif', 'psnr', 'ssim', 'scdet') {
    if ($flt -notmatch "\s$f\s") { $failures.Add("FFmpeg lacks the filter $f") }
}
# A real encode with the CPU encoders (hardware encoders depend on the PC's card; the app tests them at run time).
# testsrc2 carries no colour tags, so zscale is told what the input is (it refuses to guess).
$tmp = Join-Path ([IO.Path]::GetTempPath()) "shinji-bundle-check-$PID.mp4"
$r = Run $ff @('-hide_banner', '-v', 'error', '-y', '-f', 'lavfi', '-i', 'testsrc2=size=1080x1920:rate=60:duration=1', '-vf', 'zscale=min=709:pin=709:tin=709:rin=full:m=709:p=709:t=709:r=limited,format=yuv420p',
    '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '18', '-movflags', '+faststart', $tmp)
if ($r.Code -ne 0 -or -not (Test-Path $tmp)) { $failures.Add("A test encode failed: $($r.Text)") } else { Remove-Item $tmp }

foreach ($w in 'ai\rife\rife-ncnn-vulkan.exe', 'ai\realesrgan\realesrgan-ncnn-vulkan.exe') {
    $r = Run (Join-Path $Stage $w) @('-h')
    if ($loadFailures -contains $r.Code) { $failures.Add("$w does not load on this Windows (exit $('0x{0:X8}' -f $r.Code)): a DLL is missing") }
    elseif ($r.Text -notmatch 'Usage') { $failures.Add("$w did not print its usage (exit $($r.Code))") }
}

if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "Bundle OK: FFmpeg ($((Run $ff @('-hide_banner','-version')).Text.Split("`n")[0].Trim())), RIFE, Real-ESRGAN"
exit 0
