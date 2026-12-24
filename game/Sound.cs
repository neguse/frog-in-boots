// 音。どの音も波形の式 (Waves.cs) から合成する。
// 合成は 1 フレームに少しずつ進め (Web で最初のフレームを止めない)、できた音は毎フレーム宣言し直して消えないようにする。
// 楽器の音は 1 つの高さで作り、鳴らす時の pitch (再生速度の倍率) で音階の音にする。

using Lub;
using Lubx;

class SoundDef
{
    public required string Name;
    public required float Dur;
    public required int Rate;
    public required IWave Wave;
    // 継ぎ目なくつながる音か。
    public bool Loops = false;
    public List<float> Data = [];

    public string Key() => $"tth/snd/{Name}";
    public int Total() => (int)Math.Floor(Dur * Rate);
    public bool Ready() => Data.Count >= Total();
}

record struct SoundCue(float At, string Name, float Vol, float Pitch);

static class Sound
{
    // 波形の式を変えたら上げる。
    const int Version = 1;
    const int BudgetPerFrame = 24000;

    static readonly List<SoundDef> defs = [
        new SoundDef { Name = "pluck", Dur = 0.7f, Rate = 44100, Wave = new PluckWave { } },
        new SoundDef { Name = "bell", Dur = 1.2f, Rate = 44100, Wave = new BellWave { } },
        new SoundDef { Name = "pad", Dur = 8.0f, Rate = 22050, Wave = new PadWave { }, Loops = true },
        new SoundDef { Name = "boing", Dur = 0.4f, Rate = 44100, Wave = new BoingWave { } },
        new SoundDef { Name = "stab", Dur = 0.5f, Rate = 44100, Wave = new StabWave { } },
        new SoundDef { Name = "hum", Dur = 1.0f, Rate = 22050, Wave = new HumWave { }, Loops = true },
        new SoundDef { Name = "thud", Dur = 0.25f, Rate = 44100, Wave = new ThudWave { } },
        new SoundDef { Name = "shatter", Dur = 0.5f, Rate = 44100, Wave = new ShatterWave { } },
        new SoundDef { Name = "pop", Dur = 0.14f, Rate = 44100, Wave = new PopWave { } },
        new SoundDef { Name = "squish", Dur = 0.32f, Rate = 44100, Wave = new SquishWave { } },
        new SoundDef { Name = "blip", Dur = 0.2f, Rate = 44100, Wave = new BlipWave { } },
        new SoundDef { Name = "impact", Dur = 0.9f, Rate = 44100, Wave = new ImpactWave { } },
        new SoundDef { Name = "fall", Dur = 1.1f, Rate = 44100, Wave = new FallWave { } },
    ];
    static List<SoundCue> cues = [];
    static float clock = 0;

    // F のメジャー・ペンタトニック。F4 を 1 とした再生速度の倍率。
    static readonly List<float> scale = [1.0f, 1.125f, 1.25f, 1.5f, 1.6667f, 2.0f, 2.25f, 2.5f, 3.0f, 3.3333f, 4.0f, 4.5f, 5.0f];

    public static float Note(int degree) => scale[Math.Clamp(degree, 0, scale.Count - 1)];

    // 合成し終えた音の最大値と RMS を log に出す (割れと小ささを確かめる)。
    static void Report(SoundDef d)
    {
        float peak = 0.0f;
        float sum = 0.0f;
        foreach (var v in d.Data)
        {
            peak = Math.Max(peak, Math.Abs(v));
            sum = sum + v * v;
        }
        float rms = Math.Sqrt(sum / Math.Max(1, d.Data.Count));
        Console.WriteLine($"sound {d.Key()} peak={peak} rms={rms} samples={d.Data.Count}");
    }

    // 続きを n サンプル合成する。
    static void Synthesize(SoundDef d, int n)
    {
        int total = d.Total();
        int fade = d.Rate * 3 / 1000;
        for (int i = 0; i < n; i++)
        {
            int k = d.Data.Count;
            float v = d.Wave.At((float)k / d.Rate, (float)k / total);
            // 末尾 3 ms は 0 へ落としてクリックを防ぐ (ループの音はつながるので落とさない)
            if (!d.Loops && k > total - fade)
                v = v * (total - k) / fade;
            d.Data.Add(Math.Max(-1.0f, Math.Min(1.0f, v)));
        }
    }

    // 毎フレーム呼ぶ。合成を少し進め、できた音を宣言し直し、予約した音を鳴らす。
    // report が true なら、合成し終えた音の大きさを log に出す。
    public static void Update(float dt, bool report)
    {
        int budget = BudgetPerFrame;
        foreach (var d in defs)
        {
            if (!d.Ready() && budget > 0)
            {
                int n = Math.Min(budget, d.Total() - d.Data.Count);
                Synthesize(d, n);
                budget = budget - n;
                if (report && d.Ready())
                    Report(d);
            }
            _ = Declare(d);
        }
        clock = clock + dt;
        for (int i = cues.Count - 1; i >= 0; i--)
        {
            var c = cues[i];
            if (c.At <= clock)
            {
                Play(c.Name, c.Vol, c.Pitch);
                cues.RemoveAt(i);
            }
        }
    }

    // 合成の終わった音を宣言する。まだなら null。
    static SoundRef? Declare(SoundDef d) => d.Ready()
        ? Audio.KeepSound(d.Key(), Version) ?? Audio.UseSound(d.Key(), d.Data, 1, d.Rate, Version)
        : null;

    static SoundRef? Find(string name) => defs.FirstOrNull(d => d.Name == name) is { } found ? Declare(found) : null;

    public static void Play(string name, float vol, float pitch = 1.0f, float pan = 0.0f)
    {
        if (Find(name) is { } sound)
            Audio.Play(sound, volume: vol, pitch: pitch, pan: pan);
    }

    public static void Later(float delay, string name, float vol, float pitch = 1.0f)
    {
        cues.Add(new SoundCue(clock + delay, name, vol, pitch));
    }

    // 鳴らし続ける音。呼んだフレームだけ鳴り、呼ばなくなると止まる。
    public static void Loop(string name, float vol, float pitch = 1.0f)
    {
        if (Find(name) is { } sound)
            Audio.Voice($"tth/voice/{name}", sound, volume: vol, pitch: pitch, loop: true);
    }

    public static void ClearLater()
    {
        cues.Clear();
    }
}
