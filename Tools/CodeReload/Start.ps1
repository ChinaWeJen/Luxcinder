[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$TmlInstall, [string]$ModsPath, [switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$tml = [IO.Path]::GetFullPath($TmlInstall)
$session = Join-Path $root ('bin/CodeSessions/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $session -Force | Out-Null
function RunDotnet([string[]]$Arguments) { & dotnet @Arguments; if ($LASTEXITCODE -ne 0) { throw 'Code reload preparation failed; see diagnostics.' } }
RunDotnet -Arguments @('build', (Join-Path $PSScriptRoot 'CodeReload.csproj'), "-p:TmlInstall=$tml", '-v:q')
$helper = Join-Path $PSScriptRoot 'bin/Debug/net8.0/CodeReload.dll'
$response = Join-Path $session 'compile.rsp'
$intermediate = (Join-Path $session 'obj/').Replace('\','/')
$output = (Join-Path $session 'output/').Replace('\','/')
RunDotnet -Arguments @('build', (Join-Path $root 'Luxcinder.csproj'), '-p:BuildMod=false', '-p:Obfuscate=false', '-p:LuxcinderDevelopment=true',
    '-p:Configuration=Debug', '-p:Optimize=false', '-p:DebugType=portable', "-p:TmlInstall=$tml", '-p:TargetFramework=net8.0',
    "-p:BaseIntermediateOutputPath=$intermediate", "-p:OutputPath=$output", '-p:ProvideCommandLineArgs=true',
    "-p:CodeReloadArguments=$response", '-v:q')
if (!(Test-Path $response) -or (Get-Item $response).Length -eq 0) { throw 'Compiler argument export failed.' }
$compiler = Start-Process dotnet -ArgumentList @('"' + $helper + '"', 'watch', '"' + $response + '"', '"' + $root + '"', '"' + $session + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session 'compiler.log') -RedirectStandardError (Join-Path $session 'compiler-error.log')
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (!(Test-Path (Join-Path $session 'baseline.json'))) {
        if ($compiler.HasExited -or [DateTime]::UtcNow -gt $deadline) { Get-Content (Join-Path $session 'compiler-error.log'); throw 'Code baseline failed.' }
        Start-Sleep -Milliseconds 250
    }
    & (Join-Path $root 'Dev.ps1') -TmlInstall $tml -StageOnly
    $stage = Join-Path $root 'bin/Packages/Development'
    Push-Location $tml
    try { RunDotnet -Arguments @((Join-Path $tml 'tModLoader.dll'), '-server', '-build', $root, '-eac', (Join-Path $session 'Luxcinder.dll'), '-tmlsavedirectory', $stage) }
    finally { Pop-Location }
    if ($PrepareOnly) { Write-Host "Baseline packaged at $session. PrepareOnly stops its compiler; use a new full session to play."; return }
    & (Join-Path $root 'Dev.ps1') -InstallStaged -ModsPath $ModsPath
    $config = Get-Content (Join-Path $tml 'tModLoader.runtimeconfig.json') -Raw | ConvertFrom-Json
    $config.runtimeOptions.configProperties.'System.Reflection.Metadata.MetadataUpdater.IsSupported' = $true
    $runtime = Join-Path $session 'development.runtimeconfig.json'
    $config | ConvertTo-Json -Depth 20 | Set-Content $runtime -Encoding utf8
    $previousModifiable = $env:DOTNET_MODIFIABLE_ASSEMBLIES; $previousSession = $env:LUXCINDER_CODE_SESSION
    try {
        $env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'; $env:LUXCINDER_CODE_SESSION = $session
        Push-Location $tml
        try { RunDotnet -Arguments @('exec', '--runtimeconfig', $runtime, '--depsfile', (Join-Path $tml 'tModLoader.deps.json'), '--additionalprobingpath', (Join-Path $tml 'Libraries'), (Join-Path $tml 'tModLoader.dll')) }
        finally { Pop-Location }
    } finally { $env:DOTNET_MODIFIABLE_ASSEMBLIES = $previousModifiable; $env:LUXCINDER_CODE_SESSION = $previousSession }
} finally { if (!$compiler.HasExited) { Stop-Process -Id $compiler.Id } }
