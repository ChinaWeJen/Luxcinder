[CmdletBinding()]
param(
    [ValidateSet('Development', 'Production')][string]$Flavor = 'Development',
    [string]$TmlInstall = $env:TML_INSTALL,
    [string]$ModsPath,
    [switch]$CompileOnly,
    [switch]$StageOnly,
    [switch]$InstallStaged
)
$ErrorActionPreference = 'Stop'
$tools = Join-Path $PSScriptRoot 'Tools/LuxcinderDevTools/Tools'
if ($InstallStaged) {
    if ($CompileOnly -or $StageOnly) { throw 'InstallStaged cannot be combined with CompileOnly or StageOnly.' }
    & (Join-Path $tools 'Install-Staged.ps1') -Flavor $Flavor -ModsPath $ModsPath
} else {
    & (Join-Path $tools 'Build.ps1') -Flavor $Flavor -TmlInstall $TmlInstall -ModsPath $ModsPath -CompileOnly:$CompileOnly -StageOnly:$StageOnly
}
