param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [string]$RepoRoot = ""
)
# Packs selected VFExtra textures into RGB data textures (A=255, data in RGB only) plus one extra
# grayscale texture per blade for the Nightmare Contract / Bloodthirsty Blade slash trails.
# Source: VFExtra by Niels Dewitte - https://www.nielsdewitte.be/VFExtra/ - CC BY 4.0
#   NightmareVF.png      R=T_SmearNoise005  G=T_SmearVoronoise010  B=T_DisplacePatternBlur010
#   BloodthirstyVF.png   R=T_SmearNoise002  G=T_SmearVoronoise011  B=T_DisplaceVoronoiseBlur003
#   NightmareVFExtra.png      gray=T_GradientNoise009
#   BloodthirstyVFExtra.png   gray=T_VoronoiNoise002
if (-not $RepoRoot) { $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path }
Add-Type -AssemblyName System.Drawing
$outDir = Join-Path $RepoRoot "Assets\Textures\Trails"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Convert-Gray([string]$path, [int]$size) {
    $src = [System.Drawing.Bitmap]::new($path)
    $dst = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($dst)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($src, 0, 0, $size, $size)
    $g.Dispose()
    $src.Dispose()
    $rect = [System.Drawing.Rectangle]::new(0, 0, $size, $size)
    $data = $dst.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($size * $size * 4)
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
    $dst.UnlockBits($data)
    $dst.Dispose()
    $gray = New-Object byte[] ($size * $size)
    for ($i = 0; $i -lt $gray.Length; $i++) {
        $b = $bytes[$i * 4]; $gg = $bytes[$i * 4 + 1]; $r = $bytes[$i * 4 + 2]
        $gray[$i] = [byte][math]::Round(0.299 * $r + 0.587 * $gg + 0.114 * $b)
    }
    return ,$gray
}

function Save-Pack([byte[]]$r, [byte[]]$g, [byte[]]$b, [int]$size, [string]$outPath) {
    $outBytes = New-Object byte[] ($size * $size * 4)
    for ($i = 0; $i -lt $r.Length; $i++) {
        $outBytes[$i * 4] = $b[$i]
        $outBytes[$i * 4 + 1] = $g[$i]
        $outBytes[$i * 4 + 2] = $r[$i]
        $outBytes[$i * 4 + 3] = 255
    }
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $rect = [System.Drawing.Rectangle]::new(0, 0, $size, $size)
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::WriteOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    [System.Runtime.InteropServices.Marshal]::Copy($outBytes, 0, $data.Scan0, $outBytes.Length)
    $bmp.UnlockBits($data)
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Save-Extra([byte[]]$gray, [int]$size, [string]$outPath) {
    Save-Pack $gray $gray $gray $size $outPath
}

$size = 1024
$sets = @(
    @{ name = "NightmareVF"; r = "SmearNoise\T_SmearNoise005.png"; g = "SmearNoise\T_SmearVoronoise010.png"; b = "DisplaceNoise\T_DisplacePatternBlur010.png"; extra = "Noise\T_GradientNoise009.png"; extraName = "NightmareVFExtra" },
    @{ name = "BloodthirstyVF"; r = "SmearNoise\T_SmearNoise002.png"; g = "SmearNoise\T_SmearVoronoise011.png"; b = "DisplaceNoise\T_DisplaceVoronoiseBlur003.png"; extra = "Noise\T_VoronoiNoise002.png"; extraName = "BloodthirstyVFExtra" }
)
foreach ($set in $sets) {
    $r = Convert-Gray (Join-Path $SourceRoot $set.r) $size
    $g = Convert-Gray (Join-Path $SourceRoot $set.g) $size
    $b = Convert-Gray (Join-Path $SourceRoot $set.b) $size
    $outPath = Join-Path $outDir ($set.name + ".png")
    Save-Pack $r $g $b $size $outPath
    Write-Output "Saved $outPath"
    $extra = Convert-Gray (Join-Path $SourceRoot $set.extra) $size
    $extraPath = Join-Path $outDir ($set.extraName + ".png")
    Save-Extra $extra $size $extraPath
    Write-Output "Saved $extraPath"
}
