[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$TmlInstall)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
& (Join-Path $PSScriptRoot 'Start.ps1') -TmlInstall $TmlInstall -PrepareOnly
$prepared = Get-ChildItem (Join-Path $root 'bin/CodeSessions') -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'baseline.json') } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$test = Join-Path $root ('bin/CodeChecks/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $test -Force | Out-Null
$source = Join-Path $root 'Common/DevelopmentBridge/CodeReloadProbe.cs'
$copy = Join-Path $test 'Probe.cs'
Copy-Item $source $copy
$lines = Get-Content (Join-Path $prepared.FullName 'compile.rsp')
$lines = $lines | ForEach-Object { if ($_.Replace('\','/').Trim('"') -match '(^|/)Common/DevelopmentBridge/CodeReloadProbe.cs$') { '"' + $copy + '"' } else { $_ } }
$response = Join-Path $test 'compile.rsp'
$lines | Set-Content $response -Encoding utf8
$helper = Join-Path $PSScriptRoot 'bin/Debug/net8.0/CodeReload.dll'
$worker = Start-Process dotnet -ArgumentList @('"' + $helper + '"', 'watch', '"' + $response + '"', '"' + $root + '"', '"' + $test + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $test 'compiler.log') -RedirectStandardError (Join-Path $test 'compiler-error.log')
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while (!(Test-Path (Join-Path $test 'baseline.json'))) {
        if ($worker.HasExited -or [DateTime]::UtcNow -gt $deadline) { Get-Content (Join-Path $test 'compiler-error.log'); throw 'Test baseline failed.' }
        Start-Sleep -Milliseconds 200
    }
    $previous = $env:DOTNET_MODIFIABLE_ASSEMBLIES
    try { $env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'; & dotnet $helper verify-session $test; if ($LASTEXITCODE -ne 0) { throw 'Full assembly delta test failed.' } }
    finally { $env:DOTNET_MODIFIABLE_ASSEMBLIES = $previous }
} finally { if (!$worker.HasExited) { Stop-Process -Id $worker.Id } }
