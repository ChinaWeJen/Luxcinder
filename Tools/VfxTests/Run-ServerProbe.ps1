[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$TmlInstall,
    [Parameter(Mandatory)][string]$World,
    [Parameter(Mandatory)][string]$StructureHelper,
    [Parameter(Mandatory)][string]$ScratchRoot
)
$ErrorActionPreference = 'Stop'
$sourceRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$package = Join-Path $sourceRoot 'bin/Packages/Development/Mods/Luxcinder.tmod'
foreach ($file in @($package, $World, $StructureHelper)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Required file missing: $file" }
}
$probeRoot = Join-Path ([IO.Path]::GetFullPath($ScratchRoot)) ('server-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$probeRoot/Mods", "$probeRoot/Worlds" -Force | Out-Null
Copy-Item -LiteralPath $package -Destination "$probeRoot/Mods/Luxcinder.tmod"
Copy-Item -LiteralPath $StructureHelper -Destination "$probeRoot/Mods/StructureHelper.tmod"
Copy-Item -LiteralPath $World -Destination "$probeRoot/Worlds/Probe.wld"
$worldData = [IO.Path]::ChangeExtension($World, '.twld')
if (Test-Path -LiteralPath $worldData) { Copy-Item -LiteralPath $worldData -Destination "$probeRoot/Worlds/Probe.twld" }
Set-Content -LiteralPath "$probeRoot/Mods/enabled.json" -Value '["Luxcinder","StructureHelper"]' -Encoding utf8
Set-Content -LiteralPath "$probeRoot/serverconfig.txt" -Value @(
    "world=$probeRoot/Worlds/Probe.wld", 'port=17778', 'maxplayers=2', 'upnp=0', 'priority=3', 'language=en-US',
    "banlist=$probeRoot/banlist.txt"
) -Encoding utf8
$start = [Diagnostics.ProcessStartInfo]::new()
$start.FileName = Join-Path $TmlInstall 'dotnet/dotnet.exe'
$start.WorkingDirectory = $TmlInstall
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.RedirectStandardInput = $true
foreach ($argument in @('tModLoader.dll', '-server', '-nosteam', '-noupnp', '-ip', '127.0.0.1',
    '-tmlsavedirectory', $probeRoot, '-config', "$probeRoot/serverconfig.txt", '-luxvfxverify')) {
    $start.ArgumentList.Add($argument)
}
$process = [Diagnostics.Process]::new()
$process.StartInfo = $start
$lines = [Collections.Generic.List[string]]::new()
$started = $false
try {
    $started = $process.Start()
    if (!$started) { throw 'Dedicated-server probe did not start.' }
    $errors = $process.StandardError.ReadToEndAsync()
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    $pendingLine = $process.StandardOutput.ReadLineAsync()
    $ready = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if (!$pendingLine.Wait(1000)) { continue }
        $line = $pendingLine.GetAwaiter().GetResult()
        if ($null -eq $line) { break }
        $lines.Add($line)
        if ($line -like '*Server started*') { $ready = $true; break }
        $pendingLine = $process.StandardOutput.ReadLineAsync()
    }
    if (!$ready) { throw 'Dedicated server did not become ready within 60 seconds; inspect the probe log.' }
    $serverLog = Join-Path $TmlInstall 'tModLoader-Logs/server.log'
    Copy-Item -LiteralPath $serverLog -Destination "$probeRoot/server.log"
    if (!(Select-String -LiteralPath "$probeRoot/server.log" -SimpleMatch '[LuxVfx] PASS dedicated-server isolation')) {
        throw 'Dedicated-server VFX isolation assertion was not reported.'
    }
    $process.StandardInput.WriteLine('exit-nosave')
    $process.StandardInput.Flush()
    $tail = $process.StandardOutput.ReadToEndAsync()
    # Some Terraria builds ignore redirected console input. Only this owned temporary-world process is stopped.
    if (!$process.WaitForExit(2000)) {
        $lines.Add('Redirected exit command was not consumed; stopping the owned isolated probe process.')
        $process.Kill()
        $process.WaitForExit(5000) | Out-Null
    }
    $lines.Add($tail.GetAwaiter().GetResult())
    $lines.Add($errors.GetAwaiter().GetResult())
    Write-Host "PASS dedicated-server world load and VFX isolation. Probe stopped. Evidence: $probeRoot"
} finally {
    if ($started -and !$process.HasExited) { $process.Kill(); $process.WaitForExit(5000) | Out-Null }
    Set-Content -LiteralPath "$probeRoot/console.log" -Value $lines -Encoding utf8
    $process.Dispose()
}
