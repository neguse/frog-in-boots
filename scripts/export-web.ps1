# Web 版を out/web に出し、枠いっぱいに表示するよう page の頭を差し替える。
# 枠が 9:16 より横長なら枠の全体に描き、縦長なら幅に合わせた 9:16 を上下の中央に置く。
# -Qa を付けると、左上に FPS を出す確認用の版にする (game/data/qa.txt を一時的に置いて page に入れる)。
param([switch]$Qa)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out/web"
$qaFile = Join-Path $root "game/data/qa.txt"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
if ($Qa) { Set-Content -Path $qaFile -Value "fps" -NoNewline }
Push-Location (Join-Path $root "game")
try {
    & ../.kit/lub/bin/lub.exe export web Game.csproj -o $out
    if ($LASTEXITCODE -ne 0) { throw "lub export failed" }
} finally {
    Pop-Location
    if (Test-Path $qaFile) { Remove-Item -Force $qaFile }
}

$head = @'
<title>Frog in Boots</title>
<meta name="theme-color" content="#0f120e">
<style>
  :root { --bg: #0f120e; --fg: #9fb39a; }
  @media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --bg: #0f120e; --fg: #9fb39a; } }
  :root[data-theme="dark"] { --bg: #0f120e; --fg: #9fb39a; }
  html, body { height: 100%; margin: 0; background: var(--bg); color: var(--fg); overflow: hidden; overscroll-behavior: none; touch-action: none; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; -webkit-tap-highlight-color: transparent; }
  body { display: flex; align-items: center; justify-content: center; font: 13px system-ui, sans-serif; }
  canvas { display: block; width: 100vw !important; height: min(100dvh, calc(100vw * 16 / 9)) !important; touch-action: none; outline: none; }
  #status { position: fixed; left: 16px; right: 16px; bottom: 12px; text-align: center; white-space: pre-wrap; }
</style>
'@

$page = Join-Path $out "index.html"
$html = [IO.File]::ReadAllText($page)
$start = $html.IndexOf("<title>")
$end = $html.IndexOf("</style>") + "</style>".Length
if ($start -lt 0 -or $end -lt $start) { throw "unexpected page head" }
$html = $html.Substring(0, $start) + $head + $html.Substring($end)

# page が player に渡す Module の、ちょうど 1 か所にある $anchor を $text に置き換える。
function Edit-Module([string]$html, [string]$anchor, [string]$text) {
    $at = $html.IndexOf($anchor)
    if ($at -lt 0 -or $html.IndexOf($anchor, $at + 1) -ge 0) { throw "unexpected page module: $anchor" }
    return $html.Substring(0, $at) + $text + $html.Substring($at + $anchor.Length)
}

# wasm を URL でなくバイト列で Emscripten に渡す。
# 配る先が CSP の connect-src を 'self' に絞っていると、page が作る blob: の URL からの fetch が止められて起動しない。
$html = Edit-Module $html "      locateFile:" "      wasmBinary: files[`"player/lub.wasm`"],`n      locateFile:"

# 描く解像度を、canvas の縦横比のまま 720x1280 と同じ画素の数にして、引数 size でゲームに渡す。
# player は起動の時に canvas の大きさを見ないので、渡さないと 720x1280 の絵が枠の形に引き伸ばされる。
$fit = @'
      arguments: ["Game.tcsb", ...(() => {
        const box = document.getElementById("canvas").getBoundingClientRect();
        if (!(box.width > 0 && box.height > 0)) return [];
        const h = Math.sqrt(720 * 1280 * box.height / box.width);
        return ["--", "size=" + Math.round(h * box.width / box.height) + "x" + Math.round(h)];
      })()],
'@
$html = Edit-Module $html '      arguments: ["Game.tcsb"],' $fit

# 配る page 自体がライセンスの表記を持つよう、lub の LICENSE、lub の第三者の一覧、フォントの OFL を、末尾に HTML のコメントで埋め込む。
# コメントの中に "--" は書けないので、続くハイフンの間に空白を挟む。
$notices = @(
    (Join-Path $root ".kit/lub/LICENSE"),
    (Join-Path $root ".kit/lub/THIRD_PARTY_LICENSES.md"),
    (Join-Path $root "game/data/fonts/BebasNeue-OFL.txt")
) | ForEach-Object { [regex]::Replace([IO.File]::ReadAllText($_), '-(?=-)', '- ') }
$comment = "<!--`nFrog in Boots: licenses of the bundled software and font`n`n" + ($notices -join "`n`n=====`n`n") + "`n-->`n"
$at = $html.LastIndexOf("</body>")
if ($at -lt 0) { throw "no </body>" }
$html = $html.Substring(0, $at) + $comment + $html.Substring($at)
[IO.File]::WriteAllText($page, $html)
Write-Host "wrote $page"
