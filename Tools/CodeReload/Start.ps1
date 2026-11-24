[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$TmlInstall,
    [string]$ModsPath,
    [string]$SavePath,
    [string]$SkipSelect,
    [switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$tml = [IO.Path]::GetFullPath($TmlInstall)
$tmlDll = Join-Path $tml 'tModLoader.dll'
$tools = Join-Path $root 'Tools/LuxcinderDevTools/Tools'
function AssertGameClosed {
    $running = Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe' OR Name = 'tModLoader.exe'" |
        Where-Object { $_.Name -eq 'tModLoader.exe' -or ($_.CommandLine -match 'tModLoader\.dll"?(\s|$)' -and $_.CommandLine -notmatch '\s-build(\s|$)') }
    if ($running) { throw 'Save your world and close tModLoader before starting a code reload session.' }
}
if ($PSBoundParameters.ContainsKey('SkipSelect') -and (!$SavePath -or $PrepareOnly -or $SkipSelect -notmatch '^[^:\r\n]+:[^:\r\n]+$')) {
    throw 'Use -SkipSelect "Player:World" with -SavePath when launching a test client.'
}
if (!$PrepareOnly) { AssertGameClosed }
if ($SavePath) {
    $SavePath = [IO.Path]::GetFullPath($SavePath)
}
$clientMods = if ($SavePath) { Join-Path $SavePath 'Mods' } else {
    Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games/Terraria/tModLoader/Mods'
}
if ($ModsPath -and [IO.Path]::GetFullPath($ModsPath).TrimEnd('\','/') -ne $clientMods.TrimEnd('\','/')) {
    throw 'The tModLoader client loads Mods under its save directory. Set -SavePath to the parent of your Mods directory.'
}
if (!$ModsPath) {
    $ModsPath = $clientMods
}
function RunDotnet([string[]]$Arguments) { & dotnet @Arguments | Out-Host; if ($LASTEXITCODE -ne 0) { throw 'Code reload preparation failed; see diagnostics.' } }
$helper = Join-Path $PSScriptRoot 'bin/Debug/net8.0/CodeReload.dll'
function New-CodeSession {
    $session = Join-Path $root ('bin/CodeSessions/' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $session -Force | Out-Null
    $response = Join-Path $session 'compile.rsp'
    $intermediate = (Join-Path $session 'obj/').Replace('\','/')
    $output = (Join-Path $session 'output/').Replace('\','/')
    RunDotnet -Arguments @('msbuild', (Join-Path $root 'Luxcinder.csproj'), '-restore', '-t:Compile', '-p:SkipCompilerExecution=true',
        '-p:BuildMod=false', '-p:Obfuscate=false', '-p:LuxcinderDevelopment=true',
        '-p:Configuration=Debug', '-p:Optimize=false', '-p:DebugType=portable', "-p:TmlInstall=$tml", '-p:TargetFramework=net8.0',
        "-p:BaseIntermediateOutputPath=$intermediate", "-p:OutputPath=$output", '-p:ProvideCommandLineArgs=true',
        "-p:CodeReloadArguments=$response", '-v:q')
    if (!(Test-Path -LiteralPath $response) -or (Get-Item -LiteralPath $response).Length -eq 0) { throw 'Compiler argument export failed.' }
    $config = Get-Content -LiteralPath (Join-Path $tml 'tModLoader.runtimeconfig.json') -Raw | ConvertFrom-Json
    $config.runtimeOptions.configProperties.'System.Reflection.Metadata.MetadataUpdater.IsSupported' = $true
    $runtime = Join-Path $session 'development.runtimeconfig.json'
    [IO.File]::WriteAllText($runtime, ($config | ConvertTo-Json -Depth 20))
    $compilerErrors = Join-Path $session 'compiler-error.log'
    $compiler = Start-Process dotnet -ArgumentList @('"' + $helper + '"', 'watch', '"' + $response + '"', '"' + $root + '"', '"' + $session + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $session 'compiler.log') -RedirectStandardError $compilerErrors
    try {
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        while (!(Test-Path -LiteralPath (Join-Path $session 'baseline.json'))) {
            if ($compiler.HasExited -or [DateTime]::UtcNow -gt $deadline) {
                $diagnostic = Get-Content -LiteralPath $compilerErrors -Encoding utf8 | Select-Object -First 3
                throw "Code baseline failed. $($diagnostic -join [Environment]::NewLine)"
            }
            Start-Sleep -Milliseconds 250
        }
        $stage = Join-Path $session 'Packages'
        & (Join-Path $tools 'Build.ps1') -TmlInstall $tml -StageOnly -StagePath $stage -DevelopmentBaseline (Join-Path $session 'Luxcinder.dll') | Out-Host
        if ($compiler.HasExited) { throw 'The delta compiler exited before the developer package was ready.' }
        return @{ Path = $session; Stage = $stage; Runtime = $runtime; Compiler = $compiler }
    } catch {
        if (!$compiler.HasExited) { Stop-Process -Id $compiler.Id }
        throw "Session preparation failed in $session. $($_.Exception.Message)"
    }
}

function Stop-Compiler($Session) {
    if ($Session -and !$Session.Compiler.HasExited) { Stop-Process -Id $Session.Compiler.Id }
}

function Write-SessionJson([string]$Path, $Value) {
    [IO.File]::WriteAllText("$Path.tmp", (ConvertTo-Json -InputObject $Value -Compress))
    [IO.File]::Move("$Path.tmp", $Path)
}

RunDotnet -Arguments @('build', (Join-Path $PSScriptRoot 'CodeReload.csproj'), "-p:TmlInstall=$tml", '-v:q')
$current = New-CodeSession
$next = $null
try {
    if ($PrepareOnly) {
        Write-Host "Baseline packaged at $($current.Stage). PrepareOnly stops its compiler."
        return $current.Path
    }

    $resume = $null
    do {
        AssertGameClosed
        & (Join-Path $tools 'Install-Staged.ps1') -ModsPath $ModsPath -StagePath $current.Stage
        if ($resume) { Write-SessionJson (Join-Path $current.Path 'resume.json') $resume }
        Write-SessionJson (Join-Path $current.Path 'launcher.json') @{ process = $PID }
        $gameHost = Join-Path $tml 'dotnet/dotnet.exe'
        if (!(Test-Path -LiteralPath $gameHost)) { $gameHost = (Get-Command dotnet).Source }
        $launch = @('exec', '--runtimeconfig', $current.Runtime, '--depsfile', (Join-Path $tml 'tModLoader.deps.json'), '--additionalprobingpath', (Join-Path $tml 'Libraries'), $tmlDll)
        if ($SavePath) { $launch += @('-tmlsavedirectory', $SavePath) }
        if ($SkipSelect -and !$resume) { $launch += @('-skipselect', $SkipSelect) }
        $info = [Diagnostics.ProcessStartInfo]::new($gameHost)
        if ($PSVersionTable.PSEdition -eq 'Core') {
            foreach ($argument in $launch) { $info.ArgumentList.Add($argument) }
        } else {
            $info.Arguments = ($launch | ForEach-Object { '"' + $_ + '"' }) -join ' '
        }
        $info.WorkingDirectory = $tml
        $info.UseShellExecute = $false
        $info.EnvironmentVariables['DOTNET_MODIFIABLE_ASSEMBLIES'] = 'debug'
        $info.EnvironmentVariables['LUXCINDER_CODE_SESSION'] = $current.Path
        Write-Host "Code reload session: $($current.Path)"
        $game = [Diagnostics.Process]::Start($info)
        $requestPath = Join-Path $current.Path 'rebuild-request.json'
        $seen = $null
        $resume = $null
        try {
            while (!$game.WaitForExit(250)) {
                if (!(Test-Path -LiteralPath $requestPath)) { continue }
                $request = [IO.File]::ReadAllText($requestPath) | ConvertFrom-Json
                if ($request.id -eq $seen -or $request.process -ne $game.Id) { continue }
                $seen = $request.id
                $resultPath = Join-Path $current.Path "rebuild-result-$seen.json"
                Stop-Compiler $next
                $next = $null
                try {
                    $next = New-CodeSession
                    Write-SessionJson $resultPath @{ id = $seen; ok = $true; message = $next.Path }
                } catch {
                    Write-Warning $_.Exception.Message
                    Write-SessionJson $resultPath @{ id = $seen; ok = $false; message = $_.Exception.Message }
                }
            }
            if ($game.ExitCode -ne 0) { throw "tModLoader exited with code $($game.ExitCode). Check the client log and $($current.Path)." }
            $savedPath = Join-Path $current.Path 'rebuild-saved.json'
            if ($next -and (Test-Path -LiteralPath $savedPath)) {
                $saved = Get-Content -LiteralPath $savedPath -Raw -Encoding utf8 | ConvertFrom-Json
                if ($saved.id -eq $seen) { $resume = $saved }
            }
        } finally { $game.Dispose() }
        if ($resume) {
            Stop-Compiler $current
            $current = $next
            $next = $null
        }
    } while ($resume)
} finally {
    Stop-Compiler $current
    Stop-Compiler $next
}
