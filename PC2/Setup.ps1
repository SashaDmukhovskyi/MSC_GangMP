$ErrorActionPreference = 'Stop'
$game = 'C:\Program Files (x86)\Steam\steamapps\common\My Summer Car'
$source = (Resolve-Path -LiteralPath "$PSScriptRoot\..\build").Path
$local = Join-Path $env:LOCALAPPDATA 'GangMP'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'GangMP Update.lnk'
if (!(Test-Path -LiteralPath "$game\mysummercar.exe")) { throw "Game not found: $game" }
if (!(Test-Path -LiteralPath "$game\mysummercar_Data\Managed\MSCLoader.dll")) { throw 'Install MSCLoader first.' }
if (!(Test-Path -LiteralPath "$game\Mods" -PathType Container)) { throw 'Mods folder missing. Check MSCLoader settings.' }
if (Get-Process -Name mysummercar -ErrorAction SilentlyContinue) { throw 'Close My Summer Car and retry.' }
. "$PSScriptRoot\Updater.ps1"
Write-Host (Update-GangMP $source $game)
New-Item -ItemType Directory -Path $local -Force | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\Updater.ps1" -Destination $local -Force
Set-Content -LiteralPath "$local\source.txt" -Value $source -Encoding UTF8
$existing = Test-Path -LiteralPath $link
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = "$PSHOME\powershell.exe"
$shortcut.Arguments = '-NoProfile -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "' + $local + '\Updater.ps1" -Watch'
$shortcut.WorkingDirectory = $local
$shortcut.Save()
if (!$existing) { Start-Process -FilePath $shortcut.TargetPath -ArgumentList $shortcut.Arguments -WindowStyle Hidden }
Write-Host "Setup complete. Check $local\status.txt"
