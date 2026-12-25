# lub の一式 (v0.2.0-rc.10、Windows x64) を .kit/lub に置く。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$kit = Join-Path $root ".kit"
New-Item -ItemType Directory -Force $kit | Out-Null
gh release download v0.2.0-rc.10 -R neguse/lub -p lub-windows-x64.zip -D $kit --clobber
if ($LASTEXITCODE -ne 0) { throw "download failed" }
# 前の版の file が残ると、dotnet がそれも一緒にコンパイルしてしまう
$old = Join-Path $kit "lub"
if (Test-Path $old) { Remove-Item -Recurse -Force $old }
Expand-Archive -Path (Join-Path $kit "lub-windows-x64.zip") -DestinationPath $kit -Force
Remove-Item (Join-Path $kit "lub-windows-x64.zip")
