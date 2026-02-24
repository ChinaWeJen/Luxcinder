$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$pattern = '(?s)\s*private const int BreathIntervalTicks = 220;\s*// 3 seconds.*?private static int DecayedStarfireDamage => BreathDamage;\s*'
$updated = [regex]::Replace($content, $pattern, "`r`n")
Set-Content -Path $path -Value $updated -Encoding UTF8
