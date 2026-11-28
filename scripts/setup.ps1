# lub の一式 (v0.2.0-rc.8、Windows x64) を .kit/lub に置く。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$kit = Join-Path $root ".kit"
New-Item -ItemType Directory -Force $kit | Out-Null
gh release download v0.2.0-rc.8 -R neguse/lub -p lub-windows-x64.zip -D $kit --clobber
Expand-Archive -Path (Join-Path $kit "lub-windows-x64.zip") -DestinationPath $kit -Force
Remove-Item (Join-Path $kit "lub-windows-x64.zip")
