#!/usr/bin/env bash
# Windows、Linux、macOS のダウンロード版を out/release/ に作る。
# Windows はこの機械 (.kit/lub) で、Linux と macOS は ssh で入れる機械で書き出して組み立て、持ち帰る。
#
#   bash scripts/package-native.sh <linux の ssh 先> <macOS の ssh 先>
#
# 起動の入口は、itch.io のページの案内 (docs/itch.md) と同じく、Windows は FrogInBoots.exe、Linux は FrogInBoots.sh、macOS は .app。
set -euo pipefail
LINUX_HOST=$1
MAC_HOST=$2
TAG=v0.2.0-rc.10
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT=$ROOT/out/release
rm -rf "$OUT"
mkdir -p "$OUT"

licenses() {
  # $1: 入れる先のフォルダ。$2: lub の一式のフォルダ。
  mkdir -p "$1/licenses"
  cp "$2/LICENSE" "$1/licenses/lub-LICENSE"
  cp "$2/THIRD_PARTY_LICENSES.md" "$1/licenses/"
  cp -r "$2/third_party" "$1/licenses/"
  cp "$ROOT/game/data/fonts/BebasNeue-OFL.txt" "$1/licenses/"
}

# Windows: lub.exe は起動の時に slang の 2 つの DLL を読むので、書き出したシェーダがあっても入れる。dxcompiler.dll はシェーダを変換する時にだけ使うので入れない。
WIN=$OUT/win/FrogInBoots
mkdir -p "$WIN"
(cd "$ROOT/game" && ../.kit/lub/bin/lub.exe export windows Game.csproj -o "$WIN")
cp "$ROOT/.kit/lub/bin/lub.exe" "$WIN/FrogInBoots.exe"
cp "$ROOT/.kit/lub/bin/SDL3.dll" "$ROOT/.kit/lub/bin/slang.dll" "$ROOT/.kit/lub/bin/slang-compiler.dll" "$WIN/"
cp -r "$ROOT/.kit/lub/bin/D3D12" "$WIN/"
licenses "$WIN" "$ROOT/.kit/lub"
(cd "$OUT/win" && powershell.exe -NoProfile -Command "Compress-Archive -Path FrogInBoots -DestinationPath ../FrogInBoots-windows-x64.zip")

# ソースを送って、向こうの一式で書き出す。
send() {
  (cd "$ROOT" && tar --exclude='.lub' --exclude='bin' --exclude='obj' -czf - game) | ssh -o BatchMode=yes "$1" "
    set -e
    rm -rf ~/tth-build && mkdir -p ~/tth-build && cd ~/tth-build && tar xzf -
    curl -sSfL -o kit.tar.gz https://github.com/neguse/lub/releases/download/$TAG/$2 && tar xzf kit.tar.gz
    cd game && ../lub/bin/lub export $3 Game.csproj -o ../out"
}

# Linux
send "$LINUX_HOST" lub-linux-x64.tar.gz linux
ssh -o BatchMode=yes "$LINUX_HOST" '
  set -e
  cd ~/tth-build && mkdir -p pkg/FrogInBoots && cp -r out/* pkg/FrogInBoots/
  cp lub/bin/lub pkg/FrogInBoots/FrogInBoots
  cp lub/bin/libSDL3.so.0 lub/bin/libslang-compiler.so.* lub/bin/libopenxr_loader.so.1 pkg/FrogInBoots/
  mkdir -p pkg/FrogInBoots/licenses && cp lub/LICENSE pkg/FrogInBoots/licenses/lub-LICENSE && cp lub/THIRD_PARTY_LICENSES.md pkg/FrogInBoots/licenses/ && cp -r lub/third_party pkg/FrogInBoots/licenses/
  cp game/data/fonts/BebasNeue-OFL.txt pkg/FrogInBoots/licenses/
  printf "#!/bin/sh\ncd \"\$(dirname \"\$0\")\" && exec ./FrogInBoots \"\$@\"\n" > pkg/FrogInBoots/FrogInBoots.sh && chmod +x pkg/FrogInBoots/FrogInBoots.sh
  cd pkg && tar czf ../FrogInBoots-linux-x64.tar.gz FrogInBoots'
scp -q "$LINUX_HOST:tth-build/FrogInBoots-linux-x64.tar.gz" "$OUT/"

# macOS: .app にまとめ、ad-hoc 署名する。
send "$MAC_HOST" lub-macos-arm64.tar.gz macos
ssh -o BatchMode=yes "$MAC_HOST" '
  set -e
  cd ~/tth-build && APP=pkg/FrogInBoots.app && mkdir -p $APP/Contents/MacOS $APP/Contents/Resources
  cp -r out/* $APP/Contents/Resources/
  cp lub/bin/lub $APP/Contents/Resources/FrogInBoots
  cp lub/bin/libSDL3.0.dylib lub/bin/libslang-compiler.*.dylib $APP/Contents/Resources/
  mkdir -p $APP/Contents/Resources/licenses && cp lub/LICENSE $APP/Contents/Resources/licenses/lub-LICENSE && cp lub/THIRD_PARTY_LICENSES.md $APP/Contents/Resources/licenses/ && cp -r lub/third_party $APP/Contents/Resources/licenses/
  cp game/data/fonts/BebasNeue-OFL.txt $APP/Contents/Resources/licenses/
  printf "#!/bin/sh\ncd \"\$(dirname \"\$0\")/../Resources\" && exec ./FrogInBoots \"\$@\"\n" > $APP/Contents/MacOS/launch && chmod +x $APP/Contents/MacOS/launch
  cat > $APP/Contents/Info.plist <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>Frog in Boots</string>
<key>CFBundleDisplayName</key><string>Frog in Boots</string>
<key>CFBundleIdentifier</key><string>game.froginboots</string>
<key>CFBundleExecutable</key><string>launch</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
<key>LSMinimumSystemVersion</key><string>13.0</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
  codesign --force --deep -s - $APP
  cd pkg && ditto -c -k --keepParent FrogInBoots.app ../FrogInBoots-macos-arm64.zip'
scp -q "$MAC_HOST:tth-build/FrogInBoots-macos-arm64.zip" "$OUT/"

ls -la "$OUT"
