[CmdletBinding()]
param(
    [ValidateSet('Development', 'Production')][string]$Flavor = 'Development',
    [string]$TmlInstall = $env:TML_INSTALL,
    [string]$ModsPath,
    [switch]$CompileOnly,
    [switch]$StageOnly,
    [string]$StagePath,
    [string]$DevelopmentBaseline
)
$ErrorActionPreference = 'Stop'
if ($CompileOnly -and $StageOnly) { throw 'Choose either CompileOnly or StageOnly.' }
if ($DevelopmentBaseline -and ($Flavor -ne 'Development' -or !$StageOnly)) { throw 'A code reload baseline requires a staged development build.' }
$toolRoot = Split-Path $PSScriptRoot -Parent
$gameRoot = Split-Path (Split-Path $toolRoot -Parent) -Parent
$bridgeRoot = Join-Path $gameRoot 'Common/DevelopmentBridge'
if (!(Test-Path -LiteralPath (Join-Path $gameRoot 'Luxcinder.csproj'))) { throw 'Run this tool from the complete Luxcinder repository.' }
if ((Split-Path $gameRoot -Leaf) -cne 'Luxcinder') { throw 'Use Luxcinder as the checkout directory name so tModLoader can identify the mod.' }
if ($Flavor -eq 'Development' -and !(Test-Path -LiteralPath (Join-Path $bridgeRoot 'DevEntry.cs'))) { throw 'The development bridge sources are missing from Common/DevelopmentBridge.' }

function Invoke-CheckedDotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE. See the preceding diagnostics." }
}

$gameProject = Join-Path $gameRoot 'Luxcinder.csproj'
if ($TmlInstall) {
    $tmlRoot = [IO.Path]::GetFullPath($TmlInstall)
} else {
    $localTargets = Join-Path (Split-Path $gameRoot -Parent) 'tModLoader.targets'
    if (!(Test-Path -LiteralPath $localTargets)) { throw 'Specify -TmlInstall with the tModLoader installation directory, or set TML_INSTALL.' }
    $tmlRoot = ((& dotnet msbuild $gameProject '-getProperty:tMLSteamPath' '-p:BuildMod=false' '-p:TargetFramework=net8.0') | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve tModLoader from the local tModLoader.targets file.' }
}
if (!(Test-Path -LiteralPath (Join-Path $tmlRoot 'tMLMod.targets')) -or !(Test-Path -LiteralPath (Join-Path $tmlRoot 'tModLoader.dll'))) { throw "Invalid tModLoader installation: $tmlRoot" }
$tmlRoot = $tmlRoot.Replace('\','/').TrimEnd('/')
if (!$ModsPath) { $ModsPath = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games/Terraria/tModLoader/Mods' }
$ModsPath = [IO.Path]::GetFullPath($ModsPath)
$stage = if ($StagePath) { [IO.Path]::GetFullPath($StagePath) } else { Join-Path $gameRoot "bin/Packages/$Flavor" }

# Always package into an isolated directory before replacing installed packages.
$achievementRoot = Join-Path $gameRoot 'Tools/ModAchievements'
$projects = if ($Flavor -eq 'Development') { @($toolRoot, $achievementRoot, $gameRoot) } else { @($achievementRoot, $gameRoot) }
foreach ($projectRoot in $projects) {
    $name = Split-Path $projectRoot -Leaf
    $project = Join-Path $projectRoot "$name.csproj"
    $intermediate = (Join-Path $projectRoot "obj/DevToolsBuild/$Flavor/").Replace('\', '/')
    $output = (Join-Path $projectRoot "bin/DevToolsBuild/$Flavor/").Replace('\', '/')
    $development = ($Flavor -eq 'Development').ToString().ToLowerInvariant()
    $assembly = "$output$name.dll"
    $properties = @("-p:TmlInstall=$tmlRoot", '-p:TargetFramework=net8.0', '-p:LangVersion=12.0', '-p:AppendTargetFrameworkToOutputPath=false',
        "-p:LuxcinderDevelopment=$development", "-p:BaseIntermediateOutputPath=$intermediate", "-p:OutputPath=$output")
    # Keep development assemblies usable by the debugger and the runtime bridge.
    if ($Flavor -eq 'Development') { $properties += '-p:Obfuscate=false' }
    if ($DevelopmentBaseline -and $projectRoot -eq $gameRoot) {
        $assembly = [IO.Path]::GetFullPath($DevelopmentBaseline)
    } else {
        Write-Host "Building $name ($Flavor; CompileOnly=$CompileOnly)"
        Invoke-CheckedDotnet (@('restore', $project, '--configfile', (Join-Path $PSScriptRoot 'NuGet.Config'), '-v:q') + $properties)
        Invoke-CheckedDotnet (@('build', $project, '--no-restore', '-v:minimal', '-p:BuildMod=false') + $properties)
    }
    Write-Host "DLL: $assembly"
    if (!$CompileOnly) {
        $arguments = @((Join-Path $tmlRoot 'tModLoader.dll'), '-server', '-build', $projectRoot, '-eac', $assembly, '-tmlsavedirectory', $stage)
        if ($Flavor -eq 'Production') { $arguments += @('-define', 'LUXCINDER_PRODUCTION') }
        Push-Location $tmlRoot
        try { Invoke-CheckedDotnet $arguments } finally { Pop-Location }
    }
}
if ($CompileOnly) { Write-Host 'Compilation only: installed .tmod packages were not changed.' }
elseif ($StageOnly) { Write-Host "Packages staged at $stage/Mods. Installed packages and the running game were not changed." }
else { & (Join-Path $PSScriptRoot 'Install-Staged.ps1') -Flavor $Flavor -ModsPath $ModsPath -StagePath $stage }
