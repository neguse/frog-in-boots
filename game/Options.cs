// 起動の時に渡す引数。`lub game/Game.csproj -- bot=strong skip=600` のように、`--` の後ろに書く。

using Lub;
using Lubx;

class Options
{
    // bot=<名前>: ボット (Bots.Names) が自動で遊ぶ。
    public string? Bot = null;
    // replay=<seed>;<押した/離した tick の列>: 記録を再生する。
    public PlayRecord? Replay = null;
    // skip=<tick>: 自動で遊ぶ回を、その tick まで一気に進める (見せ場を録画する時)。
    public int SkipTo = 0;
    // size=<幅>x<高さ>: 窓の大きさ。
    public WindowSize? Size = null;
    // density=<倍率>: 画素の密度の上限 (1 以上)。Web 版の page が渡す。
    public float? Density = null;
    // fps: 左上に FPS を出す。
    public bool ShowFps = false;
    // dayt=<秒>: 一日の時刻を固定する (時刻ごとの絵を見る)。
    public float? DayTime = null;
    // cam=ex,ey,ez,tx,ty,tz,fov: カメラを置き換える (モデルを寄って見る)。
    public Camera? Camera = null;
    // debug=ao / bloom / hdr: 途中の絵を見る。
    public Renderer3dDebugView DebugView = Renderer3dDebugView.Off;
    // nohud: 文字を描かない。
    public bool NoHud = false;
    // cover: 表紙のロゴを窓の大きさで描く (表紙の絵を撮る時)。
    public bool Cover = false;
    // sndcheck: 合成し終えた音の最大値と RMS を log に出す。
    public bool SoundCheck = false;

    public static Options Read(List<string> words)
    {
        var options = new Options { };
        foreach (var word in words)
        {
            var (name, value) = word.Cut("=") ?? (word, "");
            if (!options.Take(name, value))
                Console.WriteLine($"この引数は読めない: {word}");
        }
        return options;
    }

    // 1 つの引数を読む。知らない名前か、読めない値なら false。
    bool Take(string name, string value)
    {
        if (name == "bot")
        {
            Bot = Bots.Names().FirstOrNull(known => known == value);
            return Bot != null;
        }
        if (name == "replay")
        {
            Replay = PlayRecord.Read(value);
            return Replay != null;
        }
        if (name == "skip")
        {
            if (value.ToIntOrNull() is not { } tick)
                return false;
            SkipTo = tick;
            return true;
        }
        if (name == "size")
        {
            Size = WindowSize.Read(value);
            return Size != null;
        }
        if (name == "density")
        {
            if (value.ToFloatOrNull() is not { } density || density < 1.0f)
                return false;
            Density = density;
            return true;
        }
        if (name == "dayt")
        {
            DayTime = value.ToFloatOrNull();
            return DayTime != null;
        }
        if (name == "cam")
        {
            Camera = ReadCamera(value);
            return Camera != null;
        }
        if (name == "debug")
        {
            DebugView = value switch
            {
                "ao" => Renderer3dDebugView.Ao,
                "bloom" => Renderer3dDebugView.Bloom,
                "hdr" => Renderer3dDebugView.Hdr,
                _ => Renderer3dDebugView.Off,
            };
            return DebugView != Renderer3dDebugView.Off;
        }
        if (value != "")
            return false;
        if (name == "fps")
            ShowFps = true;
        else if (name == "nohud")
            NoHud = true;
        else if (name == "cover")
            Cover = true;
        else if (name == "sndcheck")
            SoundCheck = true;
        else
            return false;
        return true;
    }

    static Camera? ReadCamera(string value)
    {
        List<float> v = [];
        foreach (var part in value.SplitBy(","))
        {
            if (part.ToFloatOrNull() is not { } number)
                return null;
            v.Add(number);
        }
        if (v.Count != 7)
            return null;
        return new Camera
        {
            Eye = new Vec3(v[0], v[1], v[2]),
            Target = new Vec3(v[3], v[4], v[5]),
            Fov = MathUtil.Radians(v[6]),
            Near = 0.1f,
            Far = 120.0f,
        };
    }
}

record struct WindowSize(int W, int H)
{
    public static WindowSize? Read(string value)
    {
        if (value.Cut("x") is not { } cut || cut.Before.ToIntOrNull() is not { } w || cut.After.ToIntOrNull() is not { } h)
            return null;
        return w > 0 && h > 0 ? new WindowSize(w, h) : null;
    }
}

// 1 回分の遊びの記録。Sim は seed と入力だけで決まるので、同じ規則なら同じ遊びになる。
class PlayRecord
{
    public required int Seed;
    // 押したり離したりした tick。初めは離している。
    public required List<int> Toggles;

    public static PlayRecord? Read(string value)
    {
        if (value.Cut(";") is not { } cut || cut.Before.ToIntOrNull() is not { } seed)
            return null;
        List<int> toggles = [];
        if (cut.After == "")
            return new PlayRecord { Seed = seed, Toggles = toggles };
        foreach (var part in cut.After.SplitBy(","))
        {
            if (part.ToIntOrNull() is not { } tick)
                return null;
            toggles.Add(tick);
        }
        return new PlayRecord { Seed = seed, Toggles = toggles };
    }
}
