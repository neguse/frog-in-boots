# itch.io のページ

## 設定

| 項目 | 値 |
| --- | --- |
| Kind of project | HTML |
| アップロード (ブラウザ版) | `out/tth-web.zip` (`scripts/package.ps1` で作る)。「This file will be played in the browser」に印を付ける |
| アップロード (ダウンロード版) | `out/release/FrogInBoots-windows-x64.zip` (Windows)、`FrogInBoots-macos-arm64.zip` (macOS)、`FrogInBoots-linux-x64.tar.gz` (Linux)。`bash scripts/package-native.sh <Linux の ssh 先> <macOS の ssh 先>` で作る。それぞれに対応する OS の印を付ける |
| Viewport dimensions | 720 x 1280 |
| Mobile friendly | 印を付ける。Orientation は Portrait |
| Fullscreen button | 印を付ける |
| SharedArrayBuffer support | 付けない (lub の Web の player はスレッドも SharedArrayBuffer も使わない) |
| Cover image | `docs/itch/cover.png` (630 x 500) |
| Screenshots | `docs/itch/title.jpg`、`docs/itch/play-*.jpg` (720 x 1280) |
| Genre | Action |
| Tags | one-button, arcade, frog, 3D, mobile, webgpu |

## 説明文

```text
FROG IN BOOTS
Hold to grow. Release to hop.

A one-button hopping game about a frog in boots that are way too big.

HOLD to grow your boots. RELEASE to hop.

The longer you hold, the higher and farther you fly, and the more every snail you clear is worth.
But hold too long and you hit the spikes. And while you stand on your boots, any snail that bumps them knocks you out.

- Hop over snails to score. Clear many in one jump for a big bonus: snails cleared x boot level.
- Stomp a snail from above to bounce and keep the jump going. Hold while you stomp to bounce higher and farther.
  Chain stomps for bigger and bigger cheers. Points are paid when you touch the ground.
- Every shell color moves its own way:
  blue crawls, orange rushes, pink stops and goes (the dots show how long it rests), red winds up and dashes.
  Black spiky shells can't be stomped.

CONTROLS
Tap and hold anywhere. On desktop, the mouse button or Space.

The browser version requires WebGPU (recent Chrome or Edge, or Safari on iOS 26 / macOS 26 and later).
If your browser can't run it, grab a download instead:
- Windows (x64): unzip and run FrogInBoots.exe. If SmartScreen warns, choose "More info" > "Run anyway".
- macOS (Apple silicon): unzip and open Frog in Boots. If macOS blocks it, open System Settings > Privacy & Security and choose "Open Anyway".
- Linux (x64, glibc 2.39+, Vulkan): extract and run FrogInBoots.sh.

Made for Slapjam #3 (theme: One Button) with lub, a code-first game engine, and Claude Code (AI) for the code, the procedural 3D models, the synthesized sound, and bot-driven balance tuning.

CREDITS & LICENSES
Engine: lub (MIT License) — https://github.com/neguse/lub
Third-party components of lub: https://github.com/neguse/lub/blob/v0.2.0-rc.8/THIRD_PARTY_LICENSES.md
Font: Bebas Neue by Dharma Type (SIL Open Font License 1.1)
```
