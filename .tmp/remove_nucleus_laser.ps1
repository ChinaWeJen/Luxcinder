$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$pattern = '(?s)\s*private void StopLaserAttack\(\).*?\n\s*public override void FindFrame'
$replacement = "`r`n`r`n        public override void FindFrame"
$updated = [regex]::Replace($content, $pattern, $replacement)
Set-Content -Path $path -Value $updated -Encoding UTF8
