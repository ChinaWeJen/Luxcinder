$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$pattern = '(?s)\Ausing .*?\r?\n\r?\nnamespace'
$replacement = "using Microsoft.Xna.Framework`r`nusing Terraria.ModLoader`r`nusing Luxcinder.Content.NPCs`r`n`r`nnamespace"
$updated = [regex]::Replace($content, $pattern, $replacement)
Set-Content -Path $path -Value $updated -Encoding UTF8
