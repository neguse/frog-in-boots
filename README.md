# Frog in Boots (長靴をはいたカエル)

スマホ縦向きのブラウザで遊ぶ 1 ボタンのゲーム。横長の画面では遊ぶ面に寄り、高く伸びると引いて、左右の客席まで写る。[lub](https://github.com/neguse/lub) v0.2.0-rc.8 で作る。
遊びの決まりは [docs/design.md](docs/design.md)。

## 用意

```powershell
pwsh scripts/setup.ps1   # lub の一式を .kit/lub に置く
```

## 遊ぶ

```powershell
cd game
..\.kit\lub\bin\lub.exe Game.csproj
```

マウスの左ボタンか Space キーで遊ぶ。
遊んだ記録は `%APPDATA%\tth\runs.txt` に 1 行ずつ足される。

環境変数 `TTH_BOT=<ボットの名前>` でボットが遊び、`TTH_REPLAY=<seed>;<tick の列>` で記録を再生する。

## ボットで測る

```powershell
dotnet run -c Release --project bot -- --games 200            # 全ボットを集計
dotnet run -c Release --project bot -- --set GrowSpeed=6      # 値を変えて比べる
dotnet run -c Release --project bot -- --replay strong 1000   # 1 試行を TTH_REPLAY の形で出す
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
