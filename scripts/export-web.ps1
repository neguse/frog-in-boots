# Web 版を out/web に出し、スマホの縦画面いっぱいに表示するよう page の頭を差し替える。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out/web"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
Push-Location (Join-Path $root "game")
try {
    & ../.kit/lub/bin/lub.exe export web Game.csproj -o $out
    if ($LASTEXITCODE -ne 0) { throw "lub export failed" }
} finally {
    Pop-Location
}

$head = @'
<title>Tap to Hop</title>
<meta name="theme-color" content="#0f120e">
<style>
  :root { --bg: #0f120e; --fg: #9fb39a; }
  @media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --bg: #0f120e; --fg: #9fb39a; } }
  :root[data-theme="dark"] { --bg: #0f120e; --fg: #9fb39a; }
  html, body { height: 100%; margin: 0; background: var(--bg); color: var(--fg); overflow: hidden; overscroll-behavior: none; touch-action: none; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; -webkit-tap-highlight-color: transparent; }
  body { display: flex; align-items: center; justify-content: center; font: 13px system-ui, sans-serif; }
  canvas { display: block; width: min(100vw, calc(100dvh * 9 / 16)) !important; height: min(100dvh, calc(100vw * 16 / 9)) !important; touch-action: none; outline: none; }
  #status { position: fixed; left: 16px; right: 16px; bottom: 12px; text-align: center; white-space: pre-wrap; }
</style>
'@

$page = Join-Path $out "index.html"
$html = [IO.File]::ReadAllText($page)
$start = $html.IndexOf("<title>")
$end = $html.IndexOf("</style>") + "</style>".Length
if ($start -lt 0 -or $end -lt $start) { throw "unexpected page head" }
$html = $html.Substring(0, $start) + $head + $html.Substring($end)
[IO.File]::WriteAllText($page, $html)
Write-Host "wrote $page"
