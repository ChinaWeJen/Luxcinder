$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$updated = $content -replace "using Terraria.ModLoader;\r?\n", "using Terraria.ModLoader;`r`nusing Luxcinder.Common;`r`n"
Set-Content -Path $path -Value $updated -Encoding UTF8
