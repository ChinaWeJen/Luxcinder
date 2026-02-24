$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$pattern = "using Microsoft.Xna.Framework\r?\nusing Terraria.ModLoader\r?\nusing Luxcinder.Content.NPCs\r?\n"
$replacement = "using Microsoft.Xna.Framework;`r`nusing Terraria.ModLoader;`r`nusing Luxcinder.Content.NPCs;`r`n"
$updated = [regex]::Replace($content, $pattern, $replacement, 1)
Set-Content -Path $path -Value $updated -Encoding UTF8
