# Frog in Boots (長靴をはいたカエル)

スマホ縦向きのブラウザで遊ぶ 1 ボタンのゲーム。横長の画面では遊ぶ面に寄り、高く伸びると引いて、左右の客席まで写る。[lub](https://github.com/neguse/lub) v0.2.0-rc.11 で作る。
遊びの決まりは [docs/design.md](docs/design.md)。

## 用意

```powershell
pwsh scripts/setup.ps1   # lub の一式を .kit/lub に置く
```

ボットで測る時と、ゲームを `dotnet run --project game/Game.csproj` で動かす時は、.NET 11 SDK も要る。

## 遊ぶ

```powershell
cd game
..\.kit\lub\bin\lub.exe Game.csproj
```

マウスの左ボタンか Space キーで遊ぶ。
遊んだ記録は `%APPDATA%\tth\runs.txt` に 1 行ずつ足される。

`--` の後ろに書いた引数はゲームに渡る。`;` と `,` を含む引数は引用符で囲む。

```powershell
..\.kit\lub\bin\lub.exe Game.csproj -- bot=strong skip=600
..\.kit\lub\bin\lub.exe Game.csproj -- "replay=1000;1,85,223,325"
```

| 引数 | 働き |
| --- | --- |
| `bot=<ボットの名前>` | ボットが遊ぶ。名前は `idle` `hold` `mash` `tap` `fixed20` `fixed45` `strong` `safe` `human` |
| `replay=<seed>;<tick の列>` | 記録を再生する。列は、押したり離したりした tick を `,` でつないだもの |
| `skip=<tick>` | ボットか記録の回を、その tick まで一気に進める |
| `size=<幅>x<高さ>` | 窓の大きさ |
| `density=<倍率>` | 画素の密度の上限 (1 以上)。Web 版の page が渡す |
| `fps` | 左上に FPS を出す |
| `dayt=<秒>` | 一日の時刻を固定する |
| `cam=ex,ey,ez,tx,ty,tz,fov` | カメラの位置、見る点、画角 (度) を決める |
| `debug=ao` `debug=bloom` `debug=hdr` | 描く途中の絵を出す |
| `nohud` | 文字を描かない |
| `cover` | 表紙のロゴを描く |
| `sndcheck` | 合成した音の最大値と RMS を log に出す |

## ボットで測る

```powershell
dotnet run -c Release --project bot -- --games 200            # 全ボットを集計
dotnet run -c Release --project bot -- --set GrowSpeed=6      # 値を変えて比べる
dotnet run -c Release --project bot -- --replay strong 1000   # 1 試行を引数 replay の形で出す
dotnet run -c Release --project bot -- --runs $env:APPDATA\tth\runs.txt   # 人の記録を再生して集計
```

`game/Sim.cs` (規則) と `game/Bots.cs` (ボット) はゲームとボット実行で同じものを使う。

## Web にする

```powershell
pwsh scripts/export-web.ps1        # out/web/index.html (1 枚で動く)
pwsh scripts/export-web.ps1 -Qa    # 左上に FPS を出す確認用の版
pwsh scripts/package.ps1           # itch.io に上げる out/tth-web.zip
bash scripts/package-native.sh <Linux の ssh 先> <macOS の ssh 先>   # Windows、macOS、Linux のダウンロード版を out/release/ に作る
```

itch.io のページの設定、説明文、画像は [docs/itch.md](docs/itch.md) と `docs/itch/`。

## ライセンス

コードは MIT ([LICENSE](LICENSE))。フォントの Bebas Neue は SIL OFL 1.1 ([game/data/fonts/BebasNeue-OFL.txt](game/data/fonts/BebasNeue-OFL.txt))。
初期の 2D 試作のコミットには Twemoji の絵文字 (CC-BY 4.0) と M PLUS 1p (SIL OFL 1.1) が含まれる。
