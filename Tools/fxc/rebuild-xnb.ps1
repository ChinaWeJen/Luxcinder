param(
    [Parameter(Mandatory=$true)][string]$FxPath,
    [string]$FxcPath = "",
    [string]$WorkDir = ""
)
$ErrorActionPreference = 'Stop'
if (-not $FxcPath) { $FxcPath = Join-Path $PSScriptRoot 'fxc.exe' }
if (-not $WorkDir) { $WorkDir = Join-Path $env:TEMP 'opencode-fxc' }
if (-not (Test-Path $WorkDir)) { New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null }
$fxDir = Split-Path $FxPath -Parent
$name = [IO.Path]::GetFileNameWithoutExtension($FxPath)
$fxo = Join-Path $WorkDir "$name.fxo"
$xnb = Join-Path $fxDir "$name.xnb"

if (-not (Test-Path $xnb)) { throw "Template xnb not found (need existing $xnb with same header to rebuild)." }

$oldEAP = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$tmp = & $FxcPath /T fx_2_0 /nologo /Fo $fxo $FxPath 2>&1 | Out-String
$ErrorActionPreference = $oldEAP
if ($LASTEXITCODE -ne 0) { throw "fxc compile failed (exit $LASTEXITCODE): $tmp" }

$fxoBytes = [IO.File]::ReadAllBytes($fxo)
$xnbBytes = [IO.File]::ReadAllBytes($xnb)

$prefixLen = 184
if ($xnbBytes.Length -lt $prefixLen) { throw "xnb too small" }
$prefix = New-Object byte[] $prefixLen
[Array]::Copy($xnbBytes, 0, $prefix, 0, $prefixLen)

$bak = Join-Path $WorkDir "$name.before.xnb"
[IO.File]::WriteAllBytes($bak, $xnbBytes)

$ms = New-Object IO.MemoryStream
$ms.Write($prefix, 0, $prefixLen)
$ms.Write($fxoBytes, 0, $fxoBytes.Length)
$out = $ms.ToArray()

#头内长度字段必须同步，否则 FNA/Mojoshader 读到旧长度 → "MOJOSHADER unknown token":
# @6-9  文件总长 uint32 LE
# @164-165  字节码长度+16 uint16 LE
$total = $out.Length
$codeLen16 = $fxoBytes.Length + 16
[Array]::Copy([BitConverter]::GetBytes([UInt32]$total), 0, $out, 6, 4)
[Array]::Copy([BitConverter]::GetBytes([UInt16]$codeLen16), 0, $out, 164, 2)

[IO.File]::WriteAllBytes($xnb, $out)

Write-Output "OK: rebuilt $xnb (len $total) using bytecode from new .fx (hdr fields patched: total=$total code+16=$codeLen16)"
