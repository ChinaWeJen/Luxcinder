$path = "Content\NPCs\Bosses\NightmaresNucleus\NightmaresNucleus.cs"
$content = Get-Content $path -Raw
$pattern = '(?s)\s*private bool IntersectsHitCircle\(.*\n\s*}\r?\n\s*}\r?\n\s*$'
$replacement = "`r`n    }`r`n}`r`n"
$updated = [regex]::Replace($content, $pattern, $replacement)
Set-Content -Path $path -Value $updated -Encoding UTF8
