param([string]$GameDir = 'D:\Games\steam\steamapps\common\My Summer Car')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'mysummercar_Data\Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$refs = foreach ($name in 'mscorlib','System','System.Core','UnityEngine','MSCLoader','Assembly-CSharp-firstpass','PlayMaker') {
    '/reference:' + (Join-Path $managed "$name.dll")
}
function Build-GangLibrary($name, $sources) {
    & $compiler /nologo /noconfig /nostdlib /target:library /langversion:5 "/out:$output\$name.dll" @refs @sources
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $name" }
}
Build-GangLibrary ApiCheck @("$PSScriptRoot\checks\ApiCheck.cs")
Build-GangLibrary GangMP @(Get-ChildItem "$PSScriptRoot\src" -Recurse -Filter *.cs | ForEach-Object FullName)
Get-Item "$output\GangMP.dll"
(Get-FileHash -LiteralPath "$output\GangMP.dll" -Algorithm SHA256).Hash |
    Set-Content -LiteralPath "$output\GangMP.sha256" -Encoding ascii
