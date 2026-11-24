[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$TmlInstall)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$prepared = & (Join-Path $PSScriptRoot 'Start.ps1') -TmlInstall $TmlInstall -PrepareOnly
$helper = Join-Path $PSScriptRoot 'bin/Debug/net8.0/CodeReload.dll'
$gameHost = Join-Path $TmlInstall 'dotnet/dotnet.exe'
if (!(Test-Path -LiteralPath $gameHost)) { $gameHost = 'dotnet' }
$runtime = Join-Path $prepared 'development.runtimeconfig.json'
$test = Join-Path $root ('bin/CodeChecks/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $test -Force | Out-Null
$source = Join-Path $root 'Common/DevelopmentBridge/CodeReloadProbe.cs'
$copy = Join-Path $test 'Probe.cs'
Copy-Item -LiteralPath $source -Destination $copy
$sources = Join-Path $test 'Sources'
New-Item -ItemType Directory -Path $sources | Out-Null
$auxiliary = Join-Path $test 'Auxiliary.cs'
[IO.File]::WriteAllText($auxiliary, 'internal static class AuxiliaryProbe { internal static int Value() => 10; internal static int Computed => 30; internal static int Block { get { return 50; } } } internal class MemberProbe { public int this[int index] => index + 70; public static int operator +(MemberProbe a, MemberProbe b) => 90; }')
$lines = Get-Content (Join-Path $prepared 'compile.rsp')
$lines = $lines | ForEach-Object { if ($_.Replace('\','/').Trim('"') -match '(^|/)Common/DevelopmentBridge/CodeReloadProbe.cs$') { '"' + $copy + '"' } else { $_ } }
$response = Join-Path $test 'compile.rsp'
($lines + ('"' + $auxiliary + '"')) | Set-Content -LiteralPath $response -Encoding utf8
$worker = Start-Process dotnet -ArgumentList @('"' + $helper + '"', 'watch', '"' + $response + '"', '"' + $root + '"', '"' + $test + '"', '"' + $sources + '"', '"' + $source + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $test 'compiler.log') -RedirectStandardError (Join-Path $test 'compiler-error.log')
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while (!(Test-Path (Join-Path $test 'baseline.json'))) {
        if ($worker.HasExited -or [DateTime]::UtcNow -gt $deadline) { Get-Content -LiteralPath (Join-Path $test 'compiler-error.log') -Encoding utf8; throw "Test baseline failed. Check $test." }
        Start-Sleep -Milliseconds 200
    }
    $previous = $env:DOTNET_MODIFIABLE_ASSEMBLIES
    try {
        $env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'
        & $gameHost exec --runtimeconfig $runtime $helper verify-session $test
        if ($LASTEXITCODE -ne 0) { throw 'Full assembly delta test failed.' }
    }
    finally { $env:DOTNET_MODIFIABLE_ASSEMBLIES = $previous }
} finally { if (!$worker.HasExited) { Stop-Process -Id $worker.Id } }
