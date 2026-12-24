// 音。どの音も波形の式から合成する。
// 合成は 1 フレームに少しずつ進め (Web で最初のフレームを止めない)、できた音は毎フレーム宣言し直して消えないようにする。
// 楽器の音は 1 つの高さで作り、鳴らす時の Pitch (再生速度の倍率) で音階の音にする。

using Lub;
using Lubx;

class SoundDef
{
    public string Key = "";
    public float Dur = 0;
    public int Rate = 0;
    // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
    public Func<float, float, float>? Gen = null;
    public List<float> Data = [];
    public int Total = 0;
    public bool Ready = false;
}

record struct SoundCue(float At, string Name, float Vol, float Pitch);

static class Sound
{
    // 波形の式を変えたら上げる。
    const int Version = 1;
    const int BudgetPerFrame = 24000;

    static List<SoundDef> defs = [];
    static Dictionary<string, SoundDef> byName = [];
    static List<SoundCue> cues = [];
    static float clock = 0;
    static bool defined = false;

    // F のメジャー・ペンタトニック。F4 を 1 とした再生速度の倍率。
    static readonly List<float> scale = [1.0f, 1.125f, 1.25f, 1.5f, 1.6667f, 2.0f, 2.25f, 2.5f, 3.0f, 3.3333f, 4.0f, 4.5f, 5.0f];

    public static float Note(int degree) => scale[Math.Clamp(degree, 0, scale.Count - 1)];

    static float Sin(float x) => Math.Sin(x);
    static float Exp(float x) => Math.Exp(x);
    const float Tau = 6.2831853f;

    static void Define(string name, float dur, int rate, Func<float, float, float> gen)
    {
        var d = new SoundDef { };
        d.Key = $"tth/snd/{name}";
        d.Dur = dur;
        d.Rate = rate;
        d.Gen = gen;
        d.Total = (int)Math.Floor(dur * rate);
        defs.Add(d);
        byName[name] = d;
    }

    // 決定的な雑音 (音ごとに種を変える)
    // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
    static Func<float> Noise(int seed)
    {
        int st = seed;
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        return () =>
        {
            st = st ^ (st << 13);
            st = st ^ ((st >> 17) & 0x7FFF);
            st = st ^ (st << 5);
            return (st & 0xffff) / 32768.0f - 1.0f;
        };
    }

    static void DefineAll()
    {
        // 木琴に近い、柔らかい撥音 (F4)
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("pluck", 0.7f, 44100, (t, u) =>
        {
            float f = 349.23f;
            float env = (1.0f - Exp(-t * 400.0f)) * Exp(-t * 6.0f);
            float s = Sin(Tau * f * t) * 0.6f + Sin(Tau * 2.0f * f * t) * 0.25f * Exp(-t * 12.0f) + Sin(Tau * 3.0f * f * t) * 0.1f * Exp(-t * 20.0f);
            return s * env * 0.55f;
        });
        // ガラスの鈴 (F5)
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("bell", 1.2f, 44100, (t, u) =>
        {
            float f = 698.46f;
            float env = 1.0f - Exp(-t * 900.0f);
            float s = Sin(Tau * f * t) * Exp(-t * 3.0f) + Sin(Tau * 2.0f * f * t) * 0.35f * Exp(-t * 5.0f)
                + Sin(Tau * 2.76f * f * t) * 0.25f * Exp(-t * 6.5f) + Sin(Tau * 5.4f * f * t) * 0.12f * Exp(-t * 11.0f);
            return s * env * 0.32f;
        });
        // 和音の持続音 (Fmaj7 add9)。周波数を 1/8 Hz の倍数にして 8 秒で継ぎ目なくつながる。
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("pad", 8.0f, 22050, (t, u) =>
        {
            float s = 0.0f;
            s = s + Sin(Tau * 174.625f * t) + Sin(Tau * 174.875f * t);
            s = s + Sin(Tau * 220.0f * t) + Sin(Tau * 220.25f * t);
            s = s + Sin(Tau * 261.625f * t) + Sin(Tau * 261.375f * t);
            s = s + Sin(Tau * 329.625f * t) * 0.7f + Sin(Tau * 329.875f * t) * 0.7f;
            s = s + Sin(Tau * 392.0f * t) * 0.5f + Sin(Tau * 392.25f * t) * 0.5f;
            float lfo = 0.8f + 0.2f * Sin(Tau * 0.25f * t);
            return s * lfo * 0.055f;
        });
        // 押して高く跳ねた時のばねの音: 上がっていく音に、細かく揺れるうなりを付ける
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("boing", 0.4f, 44100, (t, u) =>
        {
            float wob = 0.12f * Exp(-t * 7.0f) * Sin(Tau * 17.0f * t);
            float ph = Tau * (260.0f * t + 380.0f * t * t) * (1.0f + wob);
            float env = (1.0f - Exp(-t * 500.0f)) * Exp(-t * 7.5f);
            return (Sin(ph) * 0.8f + Sin(ph * 2.0f) * 0.15f) * env * 0.5f;
        });
        // 続けて踏んだ時の短いファンファーレ (F の和音を明るい倍音で重ねる)
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("stab", 0.5f, 44100, (t, u) =>
        {
            float env = (1.0f - Exp(-t * 300.0f)) * Exp(-t * 6.0f);
            float s = Saw(349.23f * t) + Saw(440.0f * t) * 0.8f + Saw(523.25f * t) * 0.8f + Saw(698.46f * t) * 0.6f;
            float bright = 0.5f + 0.5f * Exp(-t * 10.0f);
            return s * env * 0.07f * (0.6f + 0.4f * bright);
        });
        // 伸びるブーツの唸り (1 秒で継ぎ目なくつながる)。高さは Voice の Pitch で上げる。
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("hum", 1.0f, 22050, (t, u) =>
        {
            float s = 0.0f;
            for (int n = 1; n <= 6; n++)
                s = s + Sin(Tau * 110.0f * n * t) / n;
            s = s + Sin(Tau * 165.0f * t) * 0.5f + Sin(Tau * 330.0f * t) * 0.2f;
            float trem = 0.85f + 0.15f * Sin(Tau * 8.0f * t);
            return s * trem * 0.12f;
        });
        // 着地の鈍い音
        // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
        var nThud = Noise(11);
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("thud", 0.25f, 44100, (t, u) =>
        {
            float ph = Tau * (45.0f * t + 140.0f / 18.0f * (1.0f - Exp(-t * 18.0f)));
            float click = t < 0.006f ? nThud() * (1.0f - t / 0.006f) * 0.15f : 0.0f;
            return Sin(ph) * Exp(-t * 14.0f) * 0.62f + click;
        });
        // ブーツが砕けるガラスの音
        // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
        var nGlass = Noise(23);
        float prevG = 0.0f;
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("shatter", 0.5f, 44100, (t, u) =>
        {
            float n = nGlass();
            float hp = n - prevG;
            prevG = n;
            float s = hp * Exp(-t * 14.0f) * 0.22f;
            s = s + Ping(t, 0.0f, 3200.0f, 22.0f) + Ping(t, 0.025f, 4150.0f, 26.0f) + Ping(t, 0.06f, 5300.0f, 30.0f) + Ping(t, 0.1f, 2650.0f, 18.0f);
            return s;
        });
        // 跳ぶ瞬間の上がる音
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("pop", 0.14f, 44100, (t, u) =>
        {
            float ph = Tau * (220.0f * t + 500.0f * t * t / 0.14f);
            float env = (1.0f - Exp(-t * 600.0f)) * Exp(-t * 26.0f);
            return Sin(ph) * env * 0.55f;
        });
        // 踏み潰す音
        // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
        var nSq = Noise(37);
        float lp = 0.0f;
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("squish", 0.32f, 44100, (t, u) =>
        {
            float ph = Tau * (70.0f * t + 350.0f / 14.0f * (1.0f - Exp(-t * 14.0f)));
            float blop = Sin(ph) * Exp(-t * 11.0f) * 0.6f;
            lp = lp + (nSq() - lp) * 0.12f;
            return blop + lp * Exp(-t * 18.0f) * 0.9f;
        });
        // 現れる予告の二連の音
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("blip", 0.2f, 44100, (t, u) =>
        {
            float a = t < 0.05f ? Exp(-t * 60.0f) : 0.0f;
            float b = t >= 0.09f && t < 0.14f ? Exp(-(t - 0.09f) * 60.0f) : 0.0f;
            return Sin(Tau * 1320.0f * t) * (a + b) * 0.22f;
        });
        // 死んだ瞬間の衝撃
        // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
        var nHit = Noise(51);
        float lpHit = 0.0f;
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("impact", 0.9f, 44100, (t, u) =>
        {
            lpHit = lpHit + (nHit() - lpHit) * 0.35f;
            float s = lpHit * Exp(-t * 9.0f) * 0.42f;
            s = s + Sin(Tau * 55.0f * t) * Exp(-t * 4.0f) * 0.45f;
            s = s + (Sin(Tau * 640.0f * t) + Sin(Tau * 1010.0f * t) * 0.7f + Sin(Tau * 1580.0f * t) * 0.5f) * Exp(-t * 5.0f) * 0.07f;
            return s;
        });
        // 落ちていく笛の音
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        Define("fall", 1.1f, 44100, (t, u) =>
        {
            float ph = Tau * (200.0f * t + 1200.0f / 1.6f * (1.0f - Exp(-t * 1.6f))) + 0.3f * Sin(Tau * 9.0f * t);
            float env = (1.0f - Exp(-t * 80.0f)) * Math.Pow(1.0f - u, 1.5f);
            return Sin(ph) * env * 0.22f;
        });
    }

    // 開発用: TTH_SNDCHECK=1 で、合成し終えた音の最大値と RMS を log に出す (割れと小ささを確かめる)。
    static bool check = Args.Value("sndcheck") != null;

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
        Console.WriteLine($"sound {d.Key} peak={peak} rms={rms} samples={d.Data.Count}");
    }

    // 倍音を 6 本までに抑えたのこぎり波。ph は周期の数。
    static float Saw(float ph)
    {
        float s = 0.0f;
        for (int n = 1; n <= 6; n++)
            s = s + Sin(Tau * n * ph) / n;
        return s;
    }

    static float Ping(float t, float start, float f, float decay)
    {
        if (t < start)
            return 0.0f;
        float d = t - start;
        return Sin(Tau * f * d) * Exp(-d * decay) * 0.12f;
    }

    // 毎フレーム呼ぶ。合成を少し進め、できた音を宣言し直し、予約した音を鳴らす。
    public static void Update(float dt)
    {
        if (!defined)
        {
            defined = true;
            DefineAll();
        }
        int budget = BudgetPerFrame;
        foreach (var d in defs)
        {
            if (!d.Ready && budget > 0)
            {
                int n = Math.Min(budget, d.Total - d.Data.Count);
                // TODO(tcs): a function cannot be kept: an enum with a switch, or an interface
                var gen = d.Gen ?? throw new Exception("no gen");
                for (int i = 0; i < n; i++)
                {
                    int k = d.Data.Count;
                    float v = gen((float)k / d.Rate, (float)k / d.Total);
                    // 末尾 3 ms は 0 へ落としてクリックを防ぐ (ループの音はつながるので落とさない)
                    int fade = d.Rate * 3 / 1000;
                    if (d.Key != "tth/snd/pad" && d.Key != "tth/snd/hum" && k > d.Total - fade)
                        v = v * (d.Total - k) / fade;
                    d.Data.Add(Math.Max(-1.0f, Math.Min(1.0f, v)));
                }
                budget = budget - n;
                if (d.Data.Count >= d.Total)
                {
                    d.Ready = true;
                    if (check)
                        Report(d);
                }
            }
            if (d.Ready && (Audio.KeepSound(d.Key, Version) ?? -1) < 0)
                _ = Audio.UseSound(d.Key, d.Data, 1, d.Rate, Version);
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

    static SoundRef? Handle(string name)
    {
        if (byName.GetOrNull(name) is not { } d || !d.Ready)
            return null;
        return Audio.KeepSound(d.Key, Version);
    }

    public static void Play(string name, float vol, float pitch = 1.0f, float pan = 0.0f)
    {
        if (Handle(name) is not { } h)
            return;
        Audio.Play(h, volume: vol, pitch: pitch, pan: pan);
    }

    public static void Later(float delay, string name, float vol, float pitch = 1.0f)
    {
        cues.Add(new SoundCue(clock + delay, name, vol, pitch));
    }

    // 鳴らし続ける音。呼んだフレームだけ鳴り、呼ばなくなると止まる。
    public static void Loop(string key, string name, float vol, float pitch = 1.0f)
    {
        if (Handle(name) is not { } h)
            return;
        Audio.Voice($"tth/voice/{key}", h, volume: vol, pitch: pitch, loop: true);
    }

    public static void ClearLater()
    {
        cues.Clear();
    }
}
