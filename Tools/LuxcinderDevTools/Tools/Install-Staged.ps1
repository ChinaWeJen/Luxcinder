[CmdletBinding()]
param(
    [ValidateSet('Development', 'Production')][string]$Flavor = 'Development',
    [string]$ModsPath,
    [string]$StagePath
)
$ErrorActionPreference = 'Stop'
$toolRoot = Split-Path $PSScriptRoot -Parent
$gameRoot = Split-Path (Split-Path $toolRoot -Parent) -Parent
if (!$ModsPath) { $ModsPath = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games/Terraria/tModLoader/Mods' }
$modsRoot = [IO.Path]::GetFullPath($ModsPath)
$stage = if ($StagePath) { [IO.Path]::GetFullPath($StagePath) } else { Join-Path $gameRoot "bin/Packages/$Flavor" }
$stageRoot = Join-Path $stage 'Mods'
$names = if ($Flavor -eq 'Development') { @('LuxcinderDevTools.tmod', 'ModAchievements.tmod', 'Luxcinder.tmod') } else { @('ModAchievements.tmod', 'Luxcinder.tmod') }
$handles = @()
$installed = @()
$backupRoot = Join-Path $gameRoot ('bin/PackageBackups/' + [DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
try {
    foreach ($name in $names) {
        $source = Join-Path $stageRoot $name
        if (!(Test-Path -LiteralPath $source)) { throw "Staged package not found: $source. Run Dev.ps1 -Flavor $Flavor -StageOnly first." }
        $target = Join-Path $modsRoot $name
        if (Test-Path -LiteralPath $target) {
            try { $handles += [IO.File]::Open($target, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None) }
            catch { throw 'The mod package is in use. Save your world and close tModLoader, then run Dev.ps1 -InstallStaged again. No packages were replaced.' }
        }
    }
    New-Item -ItemType Directory -Path $modsRoot -Force | Out-Null
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    foreach ($handle in $handles) {
        $handle.Position = 0
        $backup = [IO.File]::Create((Join-Path $backupRoot ([IO.Path]::GetFileName($handle.Name))))
        try { $handle.CopyTo($backup) } finally { $backup.Dispose() }
    }
    foreach ($handle in $handles) { $handle.Dispose() }
    $handles = @()
    try {
        foreach ($name in $names) {
            $installed += $name
            Copy-Item -LiteralPath (Join-Path $stageRoot $name) -Destination (Join-Path $modsRoot $name) -Force
        }
    } catch {
        foreach ($name in $installed) {
            $backup = Join-Path $backupRoot $name
            $target = Join-Path $modsRoot $name
            if (Test-Path -LiteralPath $backup) { Copy-Item -LiteralPath $backup -Destination $target -Force }
            else { Remove-Item -LiteralPath $target -Force }
        }
        throw
    }
} finally { foreach ($handle in $handles) { $handle.Dispose() } }
Write-Host "$Flavor packages installed in $modsRoot. Previous packages are saved at $backupRoot."
if ($Flavor -eq 'Development') { Write-Host 'Start tModLoader, enable LuxcinderDevTools, then press F10 in a world. The bridge should show connected and hot reload ON.' }
else { Write-Host 'Production Luxcinder installed without development bridge. The tool mod enable list was not changed.' }
