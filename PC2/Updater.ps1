param([switch]$Watch)
$ErrorActionPreference = 'Stop'

function Update-GangMP([string]$Source, [string]$GameDir) {
    if (Get-Process -Name mysummercar -ErrorAction SilentlyContinue) { return 'Waiting for game to close' }
    $mods = Join-Path $GameDir 'Mods'
    $target = Join-Path $mods 'GangMP.dll'
    $dll = Join-Path $Source 'GangMP.dll'
    $hash = (Get-Content -LiteralPath (Join-Path $Source 'GangMP.sha256') -Raw).Trim()
    if ($hash -notmatch '^[a-f0-9]{64}$') { throw 'Waiting for a valid checksum' }
    if ((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target).Hash -eq $hash) { return 'Up to date' }
    $temp = Join-Path $mods ('GangMP-' + [guid]::NewGuid() + '.tmp')
    try {
        [IO.File]::Copy($dll, $temp)
        if ((Get-FileHash -LiteralPath $temp).Hash -ne $hash) { throw 'Waiting for iCloud sync' }
        if ([Reflection.AssemblyName]::GetAssemblyName($temp).Name -ne 'GangMP') { throw 'Unexpected assembly name' }
        if (Get-Process -Name mysummercar -ErrorAction SilentlyContinue) { return 'Waiting for game to close' }
        if ([IO.File]::Exists($target)) {
            [IO.File]::Replace($temp, $target, "$target.bak")
        } else {
            [IO.File]::Move($temp, $target)
        }
        return "Installed $hash"
    } finally {
        if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
    }
}

if ($Watch) {
    $sourceDir = Get-Content -LiteralPath "$PSScriptRoot\source.txt" -Encoding UTF8
    $last = ''
    while ($true) {
        try { $result = Update-GangMP $sourceDir 'C:\Program Files (x86)\Steam\steamapps\common\My Summer Car' }
        catch { $result = $_.Exception.Message }
        if ($result -ne $last) {
            Set-Content -LiteralPath "$PSScriptRoot\status.txt" -Encoding UTF8 -Value "$(Get-Date -Format s) $result"
            $last = $result
        }
        Start-Sleep -Seconds 30
    }
}
