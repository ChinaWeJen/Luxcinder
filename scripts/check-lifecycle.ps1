param(
    [string]$Root = "."
)

$ErrorActionPreference = "Stop"

function Get-RepoFiles([string]$pattern) {
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) {
        return (& git -C $Root ls-files $pattern) | Where-Object { $_ -and $_.Trim().Length -gt 0 }
    }
    return Get-ChildItem -Path $Root -Recurse -File -Filter $pattern | ForEach-Object { $_.FullName }
}

function Test-AllowedHookFile([string]$text) {
    return ($text -match "LuxHooks\.TryInstall\(") -or ($text -match "LuxLifecycle\.TryInstallHook\(")
}

$violations = New-Object System.Collections.Generic.List[string]
$csFiles = Get-RepoFiles "*.cs"

foreach ($file in $csFiles) {
    $fullPath = Join-Path $Root $file
    if (-not (Test-Path $fullPath)) { continue }

    $text = Get-Content -Path $fullPath -Raw

    if ($text -match "MonoModHooks\.Add\(") {
        $violations.Add("${file}: 使用了 MonoModHooks.Add（禁止，改用 LuxLifecycle.TryInstallHook + new Hook(...)）")
        continue
    }

    if ($text -match "MonoModHooks\.Remove\(") {
        $violations.Add("${file}: 使用了 MonoModHooks.Remove（禁止，改用可 Dispose 的 Hook）")
        continue
    }

    $hasHookRegistry = Test-AllowedHookFile $text

    $directOn = Select-String -InputObject $text -Pattern "On_[A-Za-z0-9_]+\.[A-Za-z0-9_]+\s*\+=" -AllMatches
    if ($directOn -and -not $hasHookRegistry) {
        foreach ($m in $directOn.Matches) {
            $violations.Add("${file}: 发现直接 On_ 订阅但未通过 LuxLifecycle/LuxHooks 注册：$($m.Value)")
        }
        continue
    }

    $directIl = Select-String -InputObject $text -Pattern "IL_[A-Za-z0-9_]+\.[A-Za-z0-9_]+\s*\+=" -AllMatches
    if ($directIl -and -not $hasHookRegistry) {
        foreach ($m in $directIl.Matches) {
            $violations.Add("${file}: 发现直接 IL_ 订阅但未通过 LuxLifecycle/LuxHooks 注册：$($m.Value)")
        }
        continue
    }

    $newHook = Select-String -InputObject $text -Pattern "\bnew\s+Hook\s*\(" -AllMatches
    if ($newHook -and -not $hasHookRegistry) {
        $violations.Add("${file}: 发现 new Hook(...) 但未通过 LuxLifecycle/LuxHooks 注册（这会泄漏 detour）")
        continue
    }
}

if ($violations.Count -gt 0) {
    Write-Host "Lifecycle 检查失败：" -ForegroundColor Red
    foreach ($v in $violations) { Write-Host ("- " + $v) -ForegroundColor Red }
    exit 1
}

Write-Host "Lifecycle 检查通过。" -ForegroundColor Green
exit 0
