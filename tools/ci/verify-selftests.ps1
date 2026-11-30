#Requires -Version 7
# SPDX-License-Identifier: GPL-2.0-or-later
<#
  The recording engine's own self-tests (Program.cs, development builds only) against a build folder: a copy of the
  release stage with a development Shinji.dll put over it, so libobs, its plugins and the bundled tools are exactly what
  the installer carries. Each runs hidden with a data folder of its own (run-hidden.ps1); captures use the real desktop.
    selftest-host        libobs starts; its modules, encoders, monitors (information: a module that does not load on a
                         machine without a graphics card is reported, not failed)
    selftest-record      a 5 s recording with a pause, its clock and file length, then the replay saved after it
    replay-ram           the instant replay in memory, saved once (and a second save refused while one runs)
    replay-disk          the instant replay on the disk, saved once
    replay-quick-record  a recording beside the replay, with the quick (short) save as well
    selftest-screenshot  a screenshot of the screen
  Writes <Out>\<name>.txt for each and <Out>\selftests.txt (one line each). Exit 0 only if every required one passed.
#>
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Out,
    [string]$DataDir = (Join-Path ([IO.Path]::GetTempPath()) 'shinji-selftest-data')
)

$ErrorActionPreference = 'Stop'
$exe = Join-Path (Resolve-Path $Build).Path 'Shinji.exe'
$run = Join-Path (Split-Path $PSScriptRoot) 'run-hidden.ps1'
New-Item -ItemType Directory -Force $Out, $DataDir | Out-Null
$summary = Join-Path $Out 'selftests.txt'
Set-Content $summary "== Shinji recording self-tests $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -Encoding utf8

$tests = @(
    @{ Name = 'selftest-host'; Args = @('--selftest-host'); Required = $false },
    @{ Name = 'selftest-record'; Args = @('--selftest-record'); Required = $true },
    @{ Name = 'replay-ram'; Args = @('--selftest', '12', '--replay', 'ram'); Required = $true },
    @{ Name = 'replay-disk'; Args = @('--selftest', '12', '--replay', 'disk'); Required = $true },
    @{ Name = 'replay-quick-record'; Args = @('--selftest', '12', '--quick', '--record'); Required = $true },
    @{ Name = 'selftest-screenshot'; Args = @('--selftest-screenshot'); Required = $true }
)
$failed = @()
foreach ($t in $tests) {
    $file = Join-Path $Out "$($t.Name).txt"
    & $run -Exe $exe -Arguments $t.Args -Out $file -DataDir $DataDir -TimeoutSec 300
    $code = $LASTEXITCODE
    $text = Test-Path $file ? (Get-Content $file -Raw) : ''
    $key = @($text -split "`r?`n" | Where-Object { $_ -match 'record:|saved |encoder:|screenshot|failed modules|monitor:|FAIL|fallback' } | Select-Object -First 6) -join ' | '
    $state = $code -eq 0 ? 'PASS' : ($t.Required ? 'FAIL' : 'INFO')
    $line = "$state $($t.Name) (exit $code): $key"
    Write-Host $line
    Add-Content $summary $line -Encoding utf8
    if ($code -ne 0 -and $t.Required) { $failed += $t.Name }
}
$logs = Join-Path $DataDir 'logs'
if (Test-Path $logs) { Copy-Item $logs (Join-Path $Out 'selftest-logs') -Recurse -Force }
$end = $failed ? "== self-tests: failed: $($failed -join ', ')" : '== self-tests: every required one passed'
Write-Host $end
Add-Content $summary $end -Encoding utf8
exit ($failed ? 1 : 0)
