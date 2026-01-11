<#
.SYNOPSIS
  为 tModLoader 的 flow override 目录创建 Junction（目录联接），指向本仓库的 Assets/Flow。

.DESCRIPTION
  运行后会创建：
    <tML_SavePath>\Mods\<ModName>\flow  ->  <RepoRoot>\Assets\Flow

  这样修改仓库中的：
    Assets/Flow/Bindings/**.json
    Assets/Flow/Scripts/**.luxflow
  在游戏里“下一次触发”即可生效（无需复制文件）。

.PARAMETER ModNames
  需要创建联接的 Mod 目录名（默认：Luxcinder）。
  例如：Luxcinder、LuxcinderDebug 等。

.PARAMETER RepoRoot
  仓库根目录路径。默认自动从脚本位置推断为 Tools/Dev/../../

.PARAMETER TmlSavePath
  tModLoader 的 SavePath（包含 Mods/ 的那个目录）。
  默认会尝试探测常见路径：%USERPROFILE%\Documents\My Games\Terraria\tModLoader

.PARAMETER Force
  若目标 flow 目录已存在且不是期望的 Junction，则删除并重建。

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools\Dev\setup_flow_override_link.ps1

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools\Dev\setup_flow_override_link.ps1 -ModNames Luxcinder,LuxcinderDebug

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools\Dev\setup_flow_override_link.ps1 -TmlSavePath "F:\Document\My Games\Terraria\tModLoader"
#>

[CmdletBinding()]
param(
  [Parameter()]
  [string[]] $ModNames = @('Luxcinder'),

  [Parameter()]
  [string] $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,

  [Parameter()]
  [string] $TmlSavePath,

  [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-TmlSavePath {
  param([string] $Provided)

  if ($Provided -and (Test-Path $Provided)) {
    return (Resolve-Path $Provided).Path
  }

  $candidates = @()
  if ($env:USERPROFILE) {
    $candidates += (Join-Path $env:USERPROFILE 'Documents\My Games\Terraria\tModLoader')
    $candidates += (Join-Path $env:USERPROFILE 'OneDrive\Documents\My Games\Terraria\tModLoader')
  }
  if ($env:OneDrive) {
    $candidates += (Join-Path $env:OneDrive 'Documents\My Games\Terraria\tModLoader')
  }

  foreach ($c in $candidates | Select-Object -Unique) {
    if (Test-Path $c) {
      return (Resolve-Path $c).Path
    }
  }

  $msg = @(
    '无法自动探测 tModLoader SavePath。',
    '请使用参数 -TmlSavePath 指定（包含 Mods/ 目录的那个路径）。',
    '例如：',
    '  -TmlSavePath "C:\Users\<you>\Documents\My Games\Terraria\tModLoader"',
    '  -TmlSavePath "F:\Document\My Games\Terraria\tModLoader"'
  ) -join "`n"
  throw $msg
}

$repoRootResolved = (Resolve-Path $RepoRoot).Path
$sourceFlow = Join-Path $repoRootResolved 'Assets\Flow'
if (!(Test-Path $sourceFlow)) {
  New-Item -ItemType Directory -Path $sourceFlow -Force | Out-Null
}

$tmlSaveResolved = Resolve-TmlSavePath -Provided $TmlSavePath
$modsRoot = Join-Path $tmlSaveResolved 'Mods'
if (!(Test-Path $modsRoot)) {
  throw "找不到 Mods 目录：$modsRoot"
}

Write-Host "RepoRoot: $repoRootResolved"
Write-Host "Source:   $sourceFlow"
Write-Host "tML:      $tmlSaveResolved"
Write-Host "ModsRoot: $modsRoot"

foreach ($modName in $ModNames) {
  if ([string]::IsNullOrWhiteSpace($modName)) { continue }
  $modDir = Join-Path $modsRoot $modName.Trim()
  if (!(Test-Path $modDir)) {
    New-Item -ItemType Directory -Path $modDir -Force | Out-Null
  }

  $flowLink = Join-Path $modDir 'flow'
  if (Test-Path $flowLink) {
    $item = Get-Item $flowLink -Force
    $isLink = ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0
    $sameTarget = $false
    if ($isLink -and $item.PSObject.Properties.Name -contains 'Target') {
      $targets = @($item.Target) | Where-Object { $_ }
      $sameTarget = $targets -contains $sourceFlow
    }

    if ($isLink -and $sameTarget) {
      Write-Host "OK: $flowLink 已是 Junction -> $sourceFlow"
      continue
    }

    if (-not $Force) {
      throw "已存在且不是期望的 Junction：$flowLink（使用 -Force 重建）"
    }

    Write-Host "Rebuild: $flowLink"
    Remove-Item $flowLink -Recurse -Force
  }

  New-Item -ItemType Junction -Path $flowLink -Target $sourceFlow | Out-Null
  Write-Host "Created: $flowLink -> $sourceFlow"
}

Write-Host ''
Write-Host '完成。后续直接修改仓库 Assets/Flow 下的文件即可。'
Write-Host '注意：若你改过 C# 代码，需要在 tModLoader 中 Reload Mods 后才会生效。'

