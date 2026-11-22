# 生成 Obfuscar 最终配置（由 Luxcinder.csproj 的 ObfuscateMod 目标调用）。
# 职责：把模板里的 @TOKENS@ 替换成绝对路径；AssemblySearchPath 递归收录
# tML Libraries 下所有含 dll 的目录（Obfuscar 不递归搜索路径）。
param(
    [Parameter(Mandatory = $true)][string]$TmlDir,
    [Parameter(Mandatory = $true)][string]$InPath,
    [Parameter(Mandatory = $true)][string]$OutPath,
    [Parameter(Mandatory = $true)][string]$Template,
    [Parameter(Mandatory = $true)][string]$Output
)

$ErrorActionPreference = 'Stop'
$tmlDir = $TmlDir.TrimEnd('\') + '\'
$libRoot = Join-Path $tmlDir 'Libraries'

$dirs = @()
if (Test-Path $libRoot) {
    $dirs = Get-ChildItem $libRoot -Recurse -Filter '*.dll' -ErrorAction SilentlyContinue |
        ForEach-Object { $_.DirectoryName } |
        Sort-Object -Unique
}

# Resolve local compile references as well as tML's bundled assemblies.
$modLibRoot = Join-Path (Split-Path (Split-Path ([IO.Path]::GetFullPath($Template)) -Parent) -Parent) 'lib'
if (Test-Path -LiteralPath $modLibRoot) {
    $dirs += Get-ChildItem -LiteralPath $modLibRoot -Recurse -Filter '*.dll' |
        ForEach-Object { $_.DirectoryName }
}
$dirs = @($dirs | Sort-Object -Unique)
$sp = ($dirs | ForEach-Object { '  <AssemblySearchPath path="' + $_ + '" />' }) -join "`n"

$c = Get-Content -Raw -Encoding UTF8 $Template
$c = $c.Replace('@INPATH@', $InPath).
    Replace('@OUTPATH@', $OutPath).
    Replace('@TMLDIR@', $tmlDir).
    Replace('@SEARCHPATHS@', $sp)
[System.IO.File]::WriteAllText($Output, $c, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Obfuscar config generated: $Output (search dirs: $($dirs.Count))"
