[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$TmlInstall,
    [Parameter(Mandatory)][string]$AssemblyPath
)
$ErrorActionPreference = 'Stop'
# Validate the compiled engine/mod boundary, not a duplicate of ScreenShaderData.
Add-Type -LiteralPath (Join-Path $TmlInstall 'Libraries/mono.cecil/0.11.6/lib/netstandard2.0/Mono.Cecil.dll')
$engine = [Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $TmlInstall 'tModLoader.dll'))
$mod = [Mono.Cecil.ModuleDefinition]::ReadModule([IO.Path]::GetFullPath($AssemblyPath))
try {
    $screen = $engine.Types | Where-Object FullName -eq 'Terraria.Graphics.Shaders.ScreenShaderData'
    $apply = ($screen.Methods | Where-Object { $_.Name -eq 'Apply' }).Body.Instructions
    $textureSet = @($apply | Where-Object { $_.Operand -and $_.Operand.ToString() -like '*TextureCollection::set_Item*' })
    if ($textureSet.Count -ne 1 -or $textureSet[0].Previous.Previous.OpCode.Name -ne 'add' -or
        $textureSet[0].Previous.Previous.Previous.OpCode.Name -ne 'ldc.i4.1') {
        throw 'Engine auxiliary-image to texture-slot mapping changed; inspect ScreenShaderData.Apply.'
    }
    'PASS engine auxiliary image index maps to texture slot index + 1'
    $system = $mod.Types | Where-Object FullName -eq 'Luxcinder.Common.Graphics.Vfx.VfxSystem'
    $adapter = $system.NestedTypes | Where-Object Name -eq 'LibraryRefractionData'
    $instructions = ($adapter.Methods | Where-Object Name -eq 'Apply').Body.Instructions
    $useImage = @($instructions | Where-Object { $_.Operand -and $_.Operand.ToString() -like '*ScreenShaderData::UseImage*' })
    if ($useImage.Count -ne 1 -or $useImage[0].Previous.Previous.OpCode.Name -ne 'ldc.i4.0' -or
        $useImage[0].Previous.Operand.ToString() -notlike '*SamplerState::LinearClamp') {
        throw 'Refraction mask must bind auxiliary image zero with LinearClamp for shader sampler s1.'
    }
    'PASS compiled library mask binds auxiliary image zero with LinearClamp'
    $draw = ($engine.Types | Where-Object FullName -eq 'Terraria.Main').Methods | Where-Object Name -eq 'DoDraw'
    $calls = @($draw.Body.Instructions | Where-Object { $_.Operand -and $_.Operand.ToString() -match '::(DrawDust|DrawInterface|EndCapture)\(' })
    $dust = $calls | Where-Object { $_.Operand.Name -eq 'DrawDust' } | Select-Object -First 1
    # DoDraw also has an earlier menu capture; inspect the world capture after dust.
    $filters = $calls | Where-Object { $_.Operand.Name -eq 'EndCapture' -and $_.Offset -gt $dust.Offset } | Select-Object -First 1
    $ui = $calls | Where-Object { $_.Operand.Name -eq 'DrawInterface' } | Select-Object -First 1
    if (!$dust -or !$filters -or !$ui -or $dust.Offset -ge $filters.Offset -or $filters.Offset -ge $ui.Offset) {
        throw 'Engine world/filter/UI order changed; inspect the foreground hook.'
    }
    'PASS engine foreground hook precedes scene filters and UI'
}
finally { $engine.Dispose(); $mod.Dispose() }
