// 音の波形の式。どの式も -1..1 の値を返す。

using Lub;
using Lubx;

interface IWave
{
    // t は音の頭からの秒、u は音の長さに対する割合 (0..1)。頭から 1 サンプルずつ順に呼ぶ (雑音の音は、前のサンプルを覚えている)。
    float At(float t, float u);
}

static class Osc
{
    public const float Tau = 6.2831853f;

    // 倍音を 6 本までに抑えたのこぎり波。ph は周期の数。
    public static float Saw(float ph)
    {
        float s = 0.0f;
        for (int n = 1; n <= 6; n++)
            s = s + Math.Sin(Tau * n * ph) / n;
        return s;
    }

    public static float Ping(float t, float start, float f, float decay)
    {
        if (t < start)
            return 0.0f;
        float d = t - start;
        return Math.Sin(Tau * f * d) * Math.Exp(-d * decay) * 0.12f;
    }
}

// 決定的な雑音 (音ごとに種を変える)
class Noise
{
    public required int State;

    public float Next()
    {
        State = State ^ (State << 13);
        State = State ^ ((State >> 17) & 0x7FFF);
        State = State ^ (State << 5);
        return (State & 0xffff) / 32768.0f - 1.0f;
    }
}

// 木琴に近い、柔らかい撥音 (F4)
class PluckWave : IWave
{
    public float At(float t, float u)
    {
        float f = 349.23f;
        float env = (1.0f - Math.Exp(-t * 400.0f)) * Math.Exp(-t * 6.0f);
        float s = Math.Sin(Osc.Tau * f * t) * 0.6f + Math.Sin(Osc.Tau * 2.0f * f * t) * 0.25f * Math.Exp(-t * 12.0f) + Math.Sin(Osc.Tau * 3.0f * f * t) * 0.1f * Math.Exp(-t * 20.0f);
        return s * env * 0.55f;
    }
}

// ガラスの鈴 (F5)
class BellWave : IWave
{
    public float At(float t, float u)
    {
        float f = 698.46f;
        float env = 1.0f - Math.Exp(-t * 900.0f);
        float s = Math.Sin(Osc.Tau * f * t) * Math.Exp(-t * 3.0f) + Math.Sin(Osc.Tau * 2.0f * f * t) * 0.35f * Math.Exp(-t * 5.0f)
            + Math.Sin(Osc.Tau * 2.76f * f * t) * 0.25f * Math.Exp(-t * 6.5f) + Math.Sin(Osc.Tau * 5.4f * f * t) * 0.12f * Math.Exp(-t * 11.0f);
        return s * env * 0.32f;
    }
}

// 和音の持続音 (Fmaj7 add9)。周波数を 1/8 Hz の倍数にして 8 秒で継ぎ目なくつながる。
class PadWave : IWave
{
    public float At(float t, float u)
    {
        float s = 0.0f;
        s = s + Math.Sin(Osc.Tau * 174.625f * t) + Math.Sin(Osc.Tau * 174.875f * t);
        s = s + Math.Sin(Osc.Tau * 220.0f * t) + Math.Sin(Osc.Tau * 220.25f * t);
        s = s + Math.Sin(Osc.Tau * 261.625f * t) + Math.Sin(Osc.Tau * 261.375f * t);
        s = s + Math.Sin(Osc.Tau * 329.625f * t) * 0.7f + Math.Sin(Osc.Tau * 329.875f * t) * 0.7f;
        s = s + Math.Sin(Osc.Tau * 392.0f * t) * 0.5f + Math.Sin(Osc.Tau * 392.25f * t) * 0.5f;
        float lfo = 0.8f + 0.2f * Math.Sin(Osc.Tau * 0.25f * t);
        return s * lfo * 0.055f;
    }
}

// 押して高く跳ねた時のばねの音: 上がっていく音に、細かく揺れるうなりを付ける
class BoingWave : IWave
{
    public float At(float t, float u)
    {
        float wob = 0.12f * Math.Exp(-t * 7.0f) * Math.Sin(Osc.Tau * 17.0f * t);
        float ph = Osc.Tau * (260.0f * t + 380.0f * t * t) * (1.0f + wob);
        float env = (1.0f - Math.Exp(-t * 500.0f)) * Math.Exp(-t * 7.5f);
        return (Math.Sin(ph) * 0.8f + Math.Sin(ph * 2.0f) * 0.15f) * env * 0.5f;
    }
}

// 続けて踏んだ時の短いファンファーレ (F の和音を明るい倍音で重ねる)
class StabWave : IWave
{
    public float At(float t, float u)
    {
        float env = (1.0f - Math.Exp(-t * 300.0f)) * Math.Exp(-t * 6.0f);
        float s = Osc.Saw(349.23f * t) + Osc.Saw(440.0f * t) * 0.8f + Osc.Saw(523.25f * t) * 0.8f + Osc.Saw(698.46f * t) * 0.6f;
        float bright = 0.5f + 0.5f * Math.Exp(-t * 10.0f);
        return s * env * 0.07f * (0.6f + 0.4f * bright);
    }
}

// 伸びるブーツの唸り (1 秒で継ぎ目なくつながる)。高さは鳴らす時の pitch で上げる。
class HumWave : IWave
{
    public float At(float t, float u)
    {
        float s = 0.0f;
        for (int n = 1; n <= 6; n++)
            s = s + Math.Sin(Osc.Tau * 110.0f * n * t) / n;
        s = s + Math.Sin(Osc.Tau * 165.0f * t) * 0.5f + Math.Sin(Osc.Tau * 330.0f * t) * 0.2f;
        float trem = 0.85f + 0.15f * Math.Sin(Osc.Tau * 8.0f * t);
        return s * trem * 0.12f;
    }
}

// 着地の鈍い音
class ThudWave : IWave
{
    Noise noise = new Noise { State = 11 };

    public float At(float t, float u)
    {
        float ph = Osc.Tau * (45.0f * t + 140.0f / 18.0f * (1.0f - Math.Exp(-t * 18.0f)));
        float click = t < 0.006f ? noise.Next() * (1.0f - t / 0.006f) * 0.15f : 0.0f;
        return Math.Sin(ph) * Math.Exp(-t * 14.0f) * 0.62f + click;
    }
}

// ブーツが砕けるガラスの音
class ShatterWave : IWave
{
    Noise noise = new Noise { State = 23 };
    float before = 0;

    public float At(float t, float u)
    {
        float n = noise.Next();
        float hp = n - before;
        before = n;
        float s = hp * Math.Exp(-t * 14.0f) * 0.22f;
        s = s + Osc.Ping(t, 0.0f, 3200.0f, 22.0f) + Osc.Ping(t, 0.025f, 4150.0f, 26.0f) + Osc.Ping(t, 0.06f, 5300.0f, 30.0f) + Osc.Ping(t, 0.1f, 2650.0f, 18.0f);
        return s;
    }
}

// 跳ぶ瞬間の上がる音
class PopWave : IWave
{
    public float At(float t, float u)
    {
        float ph = Osc.Tau * (220.0f * t + 500.0f * t * t / 0.14f);
        float env = (1.0f - Math.Exp(-t * 600.0f)) * Math.Exp(-t * 26.0f);
        return Math.Sin(ph) * env * 0.55f;
    }
}

// 踏み潰す音
class SquishWave : IWave
{
    Noise noise = new Noise { State = 37 };
    float low = 0;

    public float At(float t, float u)
    {
        float ph = Osc.Tau * (70.0f * t + 350.0f / 14.0f * (1.0f - Math.Exp(-t * 14.0f)));
        float blop = Math.Sin(ph) * Math.Exp(-t * 11.0f) * 0.6f;
        low = low + (noise.Next() - low) * 0.12f;
        return blop + low * Math.Exp(-t * 18.0f) * 0.9f;
    }
}

// 現れる予告の二連の音
class BlipWave : IWave
{
    public float At(float t, float u)
    {
        float a = t < 0.05f ? Math.Exp(-t * 60.0f) : 0.0f;
        float b = t >= 0.09f && t < 0.14f ? Math.Exp(-(t - 0.09f) * 60.0f) : 0.0f;
        return Math.Sin(Osc.Tau * 1320.0f * t) * (a + b) * 0.22f;
    }
}

// 死んだ瞬間の衝撃
class ImpactWave : IWave
{
    Noise noise = new Noise { State = 51 };
    float low = 0;

    public float At(float t, float u)
    {
        low = low + (noise.Next() - low) * 0.35f;
        float s = low * Math.Exp(-t * 9.0f) * 0.42f;
        s = s + Math.Sin(Osc.Tau * 55.0f * t) * Math.Exp(-t * 4.0f) * 0.45f;
        s = s + (Math.Sin(Osc.Tau * 640.0f * t) + Math.Sin(Osc.Tau * 1010.0f * t) * 0.7f + Math.Sin(Osc.Tau * 1580.0f * t) * 0.5f) * Math.Exp(-t * 5.0f) * 0.07f;
        return s;
    }
}

// 落ちていく笛の音
class FallWave : IWave
{
    public float At(float t, float u)
    {
        float ph = Osc.Tau * (200.0f * t + 1200.0f / 1.6f * (1.0f - Math.Exp(-t * 1.6f))) + 0.3f * Math.Sin(Osc.Tau * 9.0f * t);
        float env = (1.0f - Math.Exp(-t * 80.0f)) * Math.Pow(1.0f - u, 1.5f);
        return Math.Sin(ph) * env * 0.22f;
    }
}
