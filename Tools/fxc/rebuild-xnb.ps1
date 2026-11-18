param(
    [Parameter(Mandatory=$true)][string]$FxPath,
    [string]$FxcPath = "",
    [string]$WorkDir = "",
    [switch]$NoPreshaders
)
$ErrorActionPreference = 'Stop'
if (-not $FxcPath) { $FxcPath = Join-Path $PSScriptRoot 'fxc.exe' }
if (-not $WorkDir) { $WorkDir = Join-Path $env:TEMP 'opencode-fxc' }
if (-not (Test-Path -LiteralPath $WorkDir)) { New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null }
$fxDir = Split-Path $FxPath -Parent
$name = [IO.Path]::GetFileNameWithoutExtension($FxPath)
$profilePath = [IO.Path]::ChangeExtension($FxPath, '.fxbuild.json')
if (Test-Path -LiteralPath $profilePath) {
    $profile = Get-Content -LiteralPath $profilePath -Raw | ConvertFrom-Json -ErrorAction Stop
    if ($null -eq $profile -or $profile -isnot [PSCustomObject]) { throw 'Shader build profile must be an object' }
    foreach ($property in $profile.PSObject.Properties) {
        if ($property.Name -cne 'NoPreshaders' -or $property.Value -isnot [bool]) {
            throw 'Shader build profile only supports boolean NoPreshaders'
        }
    }
    if ($profile.NoPreshaders -eq $true) { $NoPreshaders = $true }
}
$fxo = Join-Path $WorkDir "$name.fxo"
$xnb = Join-Path $fxDir "$name.xnb"
if (-not (Test-Path -LiteralPath $xnb)) { throw "Template XNB not found: $xnb" }

# XNB strings and indices use 7-bit encoded lengths. The EffectReader payload
# begins with a 32-bit bytecode length; neither its offset nor its size is fixed.
function Read-EncodedInt([IO.BinaryReader]$Reader) {
    [uint32]$value = 0
    for ($shift = 0; $shift -lt 35; $shift += 7) {
        [byte]$part = $Reader.ReadByte()
        if ($shift -eq 28 -and ($part -band 0xF8) -ne 0) { throw 'Invalid XNB encoded integer' }
        $value = $value -bor ([uint32]($part -band 0x7F) -shl $shift)
        if (($part -band 0x80) -eq 0) { return [int]$value }
    }
    throw 'Invalid XNB encoded integer'
}
$xnbBytes = [IO.File]::ReadAllBytes($xnb)
$stream = [IO.MemoryStream]::new($xnbBytes, $false)
$reader = [IO.BinaryReader]::new($stream)
try {
    if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(3)) -ne 'XNB') { throw 'Invalid XNB signature' }
    $platform = $reader.ReadByte()
    $version = $reader.ReadByte()
    $flags = $reader.ReadByte()
    if ($version -ne 5 -or ($flags -band 0xC0) -ne 0) { throw 'Only uncompressed XNB v5 templates are supported' }
    if ($reader.ReadUInt32() -ne $xnbBytes.Length) { throw 'XNB file length mismatch' }
    $count = Read-EncodedInt $reader
    if ($count -lt 1 -or $count -gt 256) { throw 'Invalid XNB reader count' }
    $types = @()
    for ($i = 0; $i -lt $count; $i++) {
        $types += $reader.ReadString()
        $null = $reader.ReadInt32()
    }
    if ((Read-EncodedInt $reader) -ne 0) { throw 'Shared-resource templates are unsupported' }
    $root = Read-EncodedInt $reader
    if ($root -lt 1 -or $root -gt $count -or $types[$root - 1] -notmatch '^Microsoft\.Xna\.Framework\.Content\.EffectReader,') { throw 'XNB root is not an EffectReader' }
    $lengthOffset = [int]$stream.Position
    $oldLength = $reader.ReadInt32()
    if ($oldLength -le 0 -or $oldLength -ne $xnbBytes.Length - $stream.Position) { throw 'Invalid effect payload length' }
} finally { $reader.Dispose(); $stream.Dispose() }

$oldEAP = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$fxcOptions = @('/T', 'fx_2_0', '/nologo', '/Fo', $fxo)
if ($NoPreshaders) { $fxcOptions += '/Op' }
$tmp = & $FxcPath @fxcOptions $FxPath 2>&1 | Out-String
$ErrorActionPreference = $oldEAP
if ($LASTEXITCODE -ne 0) { throw "fxc compile failed (exit $LASTEXITCODE): $tmp" }
$fxoBytes = [IO.File]::ReadAllBytes($fxo)
if ($fxoBytes.Length -lt 4 -or [BitConverter]::ToUInt32($fxoBytes, 0) -ne [uint32]4278126849) { throw 'Invalid compiled effect signature' }

$backup = Join-Path $WorkDir "$name.before.xnb"
[IO.File]::WriteAllBytes($backup, $xnbBytes)
$output = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($output)
try {
    $writer.Write($xnbBytes, 0, $lengthOffset)
    $writer.Write([int]$fxoBytes.Length)
    $writer.Write($fxoBytes)
    $writer.Flush()
    $out = $output.ToArray()
} finally { $writer.Dispose(); $output.Dispose() }
[Array]::Copy([BitConverter]::GetBytes([uint32]$out.Length), 0, $out, 6, 4)
[IO.File]::WriteAllBytes($xnb, $out)
Write-Output "OK: rebuilt $xnb (file=$($out.Length), bytecode offset=$($lengthOffset + 4), bytecode length=$($fxoBytes.Length))"
