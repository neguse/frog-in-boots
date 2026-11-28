# tap to hop with growing boots(仮)

スマホ縦向きのブラウザで遊ぶ 1 ボタンのゲーム。[lub](https://github.com/neguse/lub) v0.2.0-rc.8 で作る。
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
cd game
..\.kit\lub\bin\lub.exe export web Game.csproj -o ..\out\web
```

`out/web/index.html` 1 枚で動く。
