# itch.io に上げる zip (index.html 1 枚) を out/tth-web.zip に作る。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot "export-web.ps1")
$zip = Join-Path $root "out/tth-web.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path (Join-Path $root "out/web/index.html") -DestinationPath $zip
Write-Host "wrote $zip"
