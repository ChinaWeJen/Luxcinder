# 生成 Obfuscar 最终配置（由 Luxcinder.csproj 的 ObfuscateMod 目标调用）。
# 职责：把模板里的 @TOKENS@ 替换成绝对路径；AssemblySearchPath 递归收录
# tML Libraries 下所有含 dll 的目录（Obfuscar 不递归搜索路径），并收录
# .NET 8 shared runtime（Cecil 解析 const 枚举字段类型等 BCL 引用需要它）。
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

# Cecil needs the .NET 8 runtime assemblies to resolve BCL types referenced by
# constants/metadata (e.g. System.Reflection.BindingFlags const fields).
$runtimeDirs = @()
$dotnetRoots = @()
if ($env:DOTNET_ROOT) { $dotnetRoots += $env:DOTNET_ROOT }
if ($env:ProgramFiles) { $dotnetRoots += (Join-Path $env:ProgramFiles 'dotnet') }
$dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnetCommand) { $dotnetRoots += (Split-Path $dotnetCommand.Source -Parent) }
foreach ($root in @($dotnetRoots | Where-Object { $_ } | Sort-Object -Unique)) {
    $sharedRoot = Join-Path $root 'shared/Microsoft.NETCore.App'
    if (Test-Path -LiteralPath $sharedRoot) {
        $runtimeDirs += Get-ChildItem -LiteralPath $sharedRoot -Directory |
            Where-Object { $_.Name -match '^8\.' } |
            ForEach-Object { $_.FullName }
    }
}
if ($runtimeDirs.Count -eq 0 -and $dotnetCommand) {
    foreach ($line in @(& $dotnetCommand.Source '--list-runtimes' 2>$null)) {
        if ($line -match '^Microsoft\.NETCore\.App\s+(?<version>8\.\S+)\s+\[(?<path>.+)\]$') {
            $runtimeDirs += Join-Path $Matches['path'] $Matches['version']
        }
    }
}
foreach ($runtimeDir in @($runtimeDirs | Sort-Object -Unique)) {
    if ((Test-Path -LiteralPath $runtimeDir) -and ($dirs -notcontains $runtimeDir)) {
        $dirs += $runtimeDir
    }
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
