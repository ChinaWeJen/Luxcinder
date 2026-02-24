$ErrorActionPreference = 'Stop'

$root = Get-Location
$skipDirs = @('.git','bin','obj','.tmp','.vs','node_modules')
$textExts = @(
    '.cs','.json','.hjson','.lang','.txt','.md','.yml','.yaml','.ini','.cfg','.toml',
    '.props','.targets','.csproj','.sln','.xml','.config','.editorconfig','.gitattributes',
    '.gradle','.java','.kt','.kts','.js','.ts','.tsx','.jsx','.css','.scss','.less',
    '.hpp','.h','.c','.cpp','.rs','.py','.ps1','.bat','.cmd'
)

$cjkRe = [regex]::new('[\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF]')

$mojiJin = [string]::Concat([char]0x951F,[char]0x65A4,[char]0x62F7)
$mojiChars = @(
    [string][char]0xFFFD,
    $mojiJin,
    [string][char]0x00C3,
    [string][char]0x00C2,
    [string][char]0x00E2,
    [string][char]0x00A4,
    [string][char]0x00A2,
    [string][char]0x20AC,
    [string][char]0x2122,
    [string][char]0x0153,
    [string][char]0x017E,
    [string]::Concat([char]0x00EF,[char]0x00BF,[char]0x00BD)
)

$suspectPattern = '[\uFFFD]|' + [regex]::Escape($mojiJin) + '|[\u00C3].|[\u00C2].|[\u00E2]..|\u00EF\u00BF\u00BD'
$suspectRe = [regex]::new($suspectPattern)
$controlRe = [regex]::new('[\x00-\x08\x0B\x0C\x0E-\x1F]')

$utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
$utf8 = [System.Text.Encoding]::UTF8
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
$cp1252 = [System.Text.Encoding]::GetEncoding(1252)
$gbk = [System.Text.Encoding]::GetEncoding(936)

function Bytes-Equal([byte[]]$a, [byte[]]$b) {
    if ($null -eq $a -or $null -eq $b) { return $false }
    if ($a.Length -ne $b.Length) { return $false }
    for ($i = 0; $i -lt $a.Length; $i++) {
        if ($a[$i] -ne $b[$i]) { return $false }
    }
    return $true
}

function Get-Score([string]$text) {
    $cjk = $cjkRe.Matches($text).Count
    $bad = 0
    foreach ($m in $mojiChars) { $bad += ($text -split [regex]::Escape($m)).Count - 1 }
    $repl = ($text -split [regex]::Escape([string][char]0xFFFD)).Count - 1
    $ctrl = $controlRe.Matches($text).Count
    $score = $cjk * 3 - $bad * 4 - $repl * 10 - $ctrl * 6
    return @($score, $cjk, $bad, $repl, $ctrl)
}

function Fix-Line([string]$line) {
    if (-not $suspectRe.IsMatch($line)) { return @($line, $false, $null) }

    $base = Get-Score $line
    $baseScore = $base[0]; $baseCjk = $base[1]; $baseBad = $base[2]; $baseRepl = $base[3]; $baseCtrl = $base[4]

    $candidates = @()
    foreach ($enc in @('latin1','cp1252','gbk')) {
        try {
            if ($enc -eq 'latin1') { $cand = $utf8.GetString($latin1.GetBytes($line)) }
            elseif ($enc -eq 'cp1252') { $cand = $utf8.GetString($cp1252.GetBytes($line)) }
            else { $cand = $utf8.GetString($gbk.GetBytes($line)) }
        } catch {
            continue
        }
        $sc = Get-Score $cand
        $candidates += ,@($sc[0], $sc[1], $sc[2], $sc[3], $sc[4], $enc, $cand)
    }

    if ($candidates.Count -eq 0) { return @($line, $false, $null) }

    $best = $candidates | Sort-Object -Property @{Expression={$_[0]};Descending=$true} | Select-Object -First 1
    $bestScore = $best[0]; $bestCjk = $best[1]; $bestBad = $best[2]; $bestRepl = $best[3]; $bestCtrl = $best[4]
    $bestEnc = $best[5]; $bestText = $best[6]

    if ($bestScore -gt ($baseScore + 5) -and $bestBad -le $baseBad -and $bestRepl -le $baseRepl) {
        if ($bestCjk -gt $baseCjk -or $bestBad -lt $baseBad -or $bestRepl -lt $baseRepl) {
            if ($bestCtrl -le $baseCtrl) {
                return @($bestText, $true, $bestEnc)
            }
        }
    }
    return @($line, $false, $null)
}

function Is-TextCandidate([string]$path) {
    $ext = [System.IO.Path]::GetExtension($path).ToLowerInvariant()
    if ($textExts -contains $ext) { return $true }
    if ($ext -eq '') { return $true }
    return $false
}

function Has-SkipDir([string]$path) {
    foreach ($d in $skipDirs) {
        if ($path -match ('[\\/]' + [regex]::Escape($d) + '[\\/]')) { return $true }
    }
    return $false
}

$changedFiles = New-Object System.Collections.Generic.List[object]
$unchangedSuspects = New-Object System.Collections.Generic.List[string]
$nonUtf8Files = New-Object System.Collections.Generic.List[string]

Get-ChildItem -Recurse -File | ForEach-Object {
    $path = $_.FullName
    if (Has-SkipDir $path) { return }
    if (-not (Is-TextCandidate $path)) { return }

    $data = [System.IO.File]::ReadAllBytes($path)
    if ($data -contains 0) { return }

    $bom = $null
    if ($data.Length -ge 3 -and $data[0] -eq 0xEF -and $data[1] -eq 0xBB -and $data[2] -eq 0xBF) {
        $bom = ,0xEF,0xBB,0xBF
        $dataWo = $data[3..($data.Length-1)]
    } else {
        $dataWo = $data
    }

    $text = $null
    $ok = $true
    try {
        $text = $utf8Strict.GetString($dataWo)
    } catch {
        $ok = $false
    }

    if (-not $ok) {
        if ($data.Length -ge 2 -and (($data[0] -eq 0xFF -and $data[1] -eq 0xFE) -or ($data[0] -eq 0xFE -and $data[1] -eq 0xFF))) {
            return
        }
        try {
            $textGbk = $gbk.GetString($dataWo)
        } catch {
            $nonUtf8Files.Add($path)
            return
        }
        $sc = Get-Score $textGbk
        if ($sc[1] -eq 0 -and $sc[2] -eq 0) {
            $nonUtf8Files.Add($path)
            return
        }
        $bytes = $utf8.GetBytes($textGbk)
        if ($bom) {
            $out = New-Object byte[] ($bom.Length + $bytes.Length)
            [Array]::Copy($bom,0,$out,0,$bom.Length)
            [Array]::Copy($bytes,0,$out,$bom.Length,$bytes.Length)
        } else {
            $out = $bytes
        }
        if (-not (Bytes-Equal $data $out)) {
            [System.IO.File]::WriteAllBytes($path, $out)
            $changedFiles.Add(@($path,'gbk->utf8',$null))
        }
        return
    }

    $matches = [regex]::Matches($text, '.*?(?:\r\n|\n|\r|$)', 'Singleline')
    $changed = $false
    $encUsed = @{}
    $newLines = New-Object System.Collections.Generic.List[string]

    foreach ($m in $matches) {
        $line = $m.Value
        if ($line.Length -eq 0) { continue }
        $res = Fix-Line $line
        $fixed = $res[0]; $did = $res[1]; $enc = $res[2]
        if ($did) {
            $changed = $true
            if ($enc) { if (-not $encUsed.ContainsKey($enc)) { $encUsed[$enc] = 0 }; $encUsed[$enc]++ }
        }
        $newLines.Add($fixed)
    }

    if ($changed) {
        $newText = [string]::Concat($newLines)
        $bytes = $utf8.GetBytes($newText)
        if ($bom) {
            $out = New-Object byte[] ($bom.Length + $bytes.Length)
            [Array]::Copy($bom,0,$out,0,$bom.Length)
            [Array]::Copy($bytes,0,$out,$bom.Length,$bytes.Length)
        } else {
            $out = $bytes
        }
        if (-not (Bytes-Equal $data $out)) {
            [System.IO.File]::WriteAllBytes($path, $out)
            $encSummary = ($encUsed.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name):$($_.Value)" }) -join ','
            $changedFiles.Add(@($path,'line-fix',$(if ($encSummary) { $encSummary } else { $null })))
        }
    } else {
        if ($suspectRe.IsMatch($text)) {
            $unchangedSuspects.Add($path)
        }
    }
}

Write-Output ("CHANGED {0}" -f $changedFiles.Count)
foreach ($item in $changedFiles) {
    $p = $item[0]; $mode = $item[1]; $info = $item[2]
    if ($info) { Write-Output ("  {0}  [{1} {2}]" -f $p, $mode, $info) }
    else { Write-Output ("  {0}  [{1}]" -f $p, $mode) }
}

Write-Output ("SUSPECT_UNCHANGED {0}" -f $unchangedSuspects.Count)
foreach ($p in $unchangedSuspects) { Write-Output ("  {0}" -f $p) }

Write-Output ("NON_UTF8_UNCHANGED {0}" -f $nonUtf8Files.Count)
foreach ($p in $nonUtf8Files) { Write-Output ("  {0}" -f $p) }
