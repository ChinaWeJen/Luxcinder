[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$TmlInstall,
    [string]$ModsPath,
    [string]$SavePath,
    [switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$tml = [IO.Path]::GetFullPath($TmlInstall)
$tmlDll = Join-Path $tml 'tModLoader.dll'
$tools = Join-Path $root 'Tools/LuxcinderDevTools/Tools'
$session = Join-Path $root ('bin/CodeSessions/' + [Guid]::NewGuid().ToString('N'))
function AssertGameClosed {
    $running = Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe' OR Name = 'tModLoader.exe'" |
        Where-Object { $_.Name -eq 'tModLoader.exe' -or ($_.CommandLine -match 'tModLoader\.dll"?(\s|$)' -and $_.CommandLine -notmatch '\s-build(\s|$)') }
    if ($running) { throw 'Save your world and close tModLoader before starting a code reload session.' }
}
if (!$PrepareOnly) { AssertGameClosed }
if ($SavePath) {
    $SavePath = [IO.Path]::GetFullPath($SavePath)
    if (!$ModsPath) { $ModsPath = Join-Path $SavePath 'Mods' }
}
New-Item -ItemType Directory -Path $session -Force | Out-Null
function RunDotnet([string[]]$Arguments) { & dotnet @Arguments | Out-Host; if ($LASTEXITCODE -ne 0) { throw 'Code reload preparation failed; see diagnostics.' } }
RunDotnet -Arguments @('build', (Join-Path $PSScriptRoot 'CodeReload.csproj'), "-p:TmlInstall=$tml", '-v:q')
$helper = Join-Path $PSScriptRoot 'bin/Debug/net8.0/CodeReload.dll'
$response = Join-Path $session 'compile.rsp'
$intermediate = (Join-Path $session 'obj/').Replace('\','/')
$output = (Join-Path $session 'output/').Replace('\','/')
RunDotnet -Arguments @('msbuild', (Join-Path $root 'Luxcinder.csproj'), '-restore', '-t:Compile', '-p:SkipCompilerExecution=true',
    '-p:BuildMod=false', '-p:Obfuscate=false', '-p:LuxcinderDevelopment=true',
    '-p:Configuration=Debug', '-p:Optimize=false', '-p:DebugType=portable', "-p:TmlInstall=$tml", '-p:TargetFramework=net8.0',
    "-p:BaseIntermediateOutputPath=$intermediate", "-p:OutputPath=$output", '-p:ProvideCommandLineArgs=true',
    "-p:CodeReloadArguments=$response", '-v:q')
if (!(Test-Path $response) -or (Get-Item $response).Length -eq 0) { throw 'Compiler argument export failed.' }
$config = Get-Content -LiteralPath (Join-Path $tml 'tModLoader.runtimeconfig.json') -Raw | ConvertFrom-Json
$config.runtimeOptions.configProperties.'System.Reflection.Metadata.MetadataUpdater.IsSupported' = $true
$runtime = Join-Path $session 'development.runtimeconfig.json'
[IO.File]::WriteAllText($runtime, ($config | ConvertTo-Json -Depth 20))
$compiler = Start-Process dotnet -ArgumentList @('"' + $helper + '"', 'watch', '"' + $response + '"', '"' + $root + '"', '"' + $session + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session 'compiler.log') -RedirectStandardError (Join-Path $session 'compiler-error.log')
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while (!(Test-Path (Join-Path $session 'baseline.json'))) {
        if ($compiler.HasExited -or [DateTime]::UtcNow -gt $deadline) { Get-Content -LiteralPath (Join-Path $session 'compiler-error.log') -Encoding utf8; throw "Code baseline failed. Check $session." }
        Start-Sleep -Milliseconds 250
    }
    $stage = Join-Path $session 'Packages'
    & (Join-Path $tools 'Build.ps1') -TmlInstall $tml -StageOnly -StagePath $stage -DevelopmentBaseline (Join-Path $session 'Luxcinder.dll') | Out-Host
    if ($PrepareOnly) {
        Write-Host "Baseline packaged at $stage. PrepareOnly stops its compiler."
        return $session
    }
    AssertGameClosed
    & (Join-Path $tools 'Install-Staged.ps1') -ModsPath $ModsPath -StagePath $stage
    $config | ConvertTo-Json -Depth 20 | Set-Content $runtime -Encoding utf8
    $previousModifiable = $env:DOTNET_MODIFIABLE_ASSEMBLIES; $previousSession = $env:LUXCINDER_CODE_SESSION
    try {
        $env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'; $env:LUXCINDER_CODE_SESSION = $session
        $gameHost = Join-Path $tml 'dotnet/dotnet.exe'
        if (!(Test-Path -LiteralPath $gameHost)) { $gameHost = 'dotnet' }
        $launch = @('exec', '--runtimeconfig', $runtime, '--depsfile', (Join-Path $tml 'tModLoader.deps.json'), '--additionalprobingpath', (Join-Path $tml 'Libraries'), $tmlDll)
        if ($SavePath) { $launch += @('-tmlsavedirectory', $SavePath) }
        if ($ModsPath) { $launch += @('-modpath', [IO.Path]::GetFullPath($ModsPath)) }
        Write-Host "Code reload session: $session"
        Push-Location $tml
        try {
            & $gameHost @launch
            if ($LASTEXITCODE -ne 0) { throw "tModLoader exited with code $LASTEXITCODE. Check the client log and $session." }
        } finally { Pop-Location }
    } finally { $env:DOTNET_MODIFIABLE_ASSEMBLIES = $previousModifiable; $env:LUXCINDER_CODE_SESSION = $previousSession }
} finally { if (!$compiler.HasExited) { Stop-Process -Id $compiler.Id } }
