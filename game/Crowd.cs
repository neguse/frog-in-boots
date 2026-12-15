// 客席。袖の塔の外側の左右に段を組み、色を塗っていない紙の白の小さなカエルの模型を、まばらに座らせる。
// 同じ形がびっしり等間隔に並ぶと粒の集まりに見えるので、席の 4 つに 1 つほどにだけ座らせ、大きさをばらつかせる。
// 観客は遊ぶ面のカエルを目で追い、踏みや得点に合わせて跳ねる。続けて踏むほど、跳ねる観客が増えて高く跳ね、金に光る。
// 規則には関わらない。Sim は客席を知らない。
// 段も観客も影を落とさない。遊ぶ面の光を客席の有無で変えないためと、描く回数を減らすため。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

// 観客 1 体。席の位置と、跳ねている間の状態。
public sealed class Fan
{
    public Vec3 At;
    public float Scale;
    // 体ごとの揺らぎ (0..1)。呼吸の位相と、跳ねる速さに使う。
    public float Phase;
    // 盛り上がりに乗る順番 (0..1)。小さいほど、弱い盛り上がりでも跳ねる。
    public float Pick;
    public float HopFrom;
    public float HopTo;
    public float Amp;
    public float Glow;
}

public static class Crowd
{
    // 段の並び。いちばん内側の段の内側の縁が x = ±X0 で、外へ 1 段ごとに StepW 進んで StepH 上がる。
    const float X0 = 6.2f;
    const float StepW = 1.3f;
    const float StepH = 0.9f;
    const float FirstH = 0.8f;
    const int Steps = 26;
    const float Z0 = -1.8f;
    const float Z1 = 3.4f;
    const int PerStep = 5;
    // 席のうち、観客が座る割合。
    const float Seated = 0.26f;
    public const int Wood = 0xD9D2C6;
    public const int Plain = 0xF6F3EC;
    public const int Shade = 0xA9A198;

    static bool built;
    static Mesh3d? stands;
    static Mesh3d? fanMesh;
    static List<Fan> fans = new List<Fan>();
    static float time;

    static float Hash(int n)
    {
        int x = n * 374761393 + 668265263;
        x = (x ^ (x >> 13)) * 1274126177;
        x = x ^ (x >> 16);
        return (x & 0xffff) / 65536.0f;
    }

    static MeshData StandsMesh()
    {
        var b = new MeshBuilder();
        var c = MeshBuilder.Rgb(Wood);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < Steps; i++)
            {
                float a = X0 + StepW * i;
                float h = FirstH + StepH * i;
                float x0 = side < 0 ? -(a + StepW) : a;
                float x1 = side < 0 ? -a : a + StepW;
                b.Box(new Vec3(x0, -0.35f, Z0), new Vec3(x1, h, Z1), c, 0.0f, 0.9f);
            }
        }
        return b.Build();
    }

    public static void Build()
    {
        if (built)
            return;
        stands = new Mesh3d("tth/stands");
        stands.Rebuild(StandsMesh());
        fanMesh = new Mesh3d("tth/fan");
        fanMesh.Rebuild(Sdf.Mesh(Models.Fan(), 32));
        fans.Clear();
        int n = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < Steps; i++)
            {
                for (int j = 0; j < PerStep; j++)
                {
                    n = n + 1;
                    if (Hash(n * 11 + 3) > Seated)
                        continue;
                    // 1 段おきに半席ずらして、後ろの段の観客が前の段の間から見えるようにする
                    float z = Z0 + 0.5f + (j + (i % 2) * 0.5f) * (Z1 - Z0 - 0.9f) / PerStep + (Hash(n * 3) - 0.5f) * 0.2f;
                    float x = X0 + StepW * (i + 0.45f) + (Hash(n * 3 + 1) - 0.5f) * 0.3f;
                    fans.Add(new Fan
                    {
                        At = new Vec3(side * x, FirstH + StepH * i, z),
                        Scale = 0.8f + 0.55f * Hash(n * 13 + 9),
                        Phase = Hash(n * 3 + 2),
                        Pick = Hash(n * 7 + 5),
                    });
                }
            }
        }
        built = true;
    }

    public static void Invalidate()
    {
        built = false;
    }

    // 始め直す時に、跳ねている観客を席に戻す。
    public static void Reset()
    {
        foreach (var f in fans)
        {
            f.HopTo = 0.0f;
            f.Glow = 0.0f;
        }
    }

    public static void Update(float dt)
    {
        time = time + dt;
    }

    // 盛り上がる。power は 1 が小さな拍手で、続けて踏んだ数に合わせて大きくなる。x は世界の X で、そこに近い観客から順に跳ね始める。
    public static void Cheer(float power, float x)
    {
        float share = 0.2f + 0.2f * power;
        float amp = Math.Min(0.6f, 0.14f + 0.07f * power);
        float len = Math.Min(1.7f, 0.4f + 0.2f * power);
        float glow = MathUtil.Saturate((power - 2.0f) * 0.35f);
        foreach (var f in fans)
        {
            if (f.Pick > share)
                continue;
            float from = time + Math.Abs(f.At.X - x) * 0.03f + f.Phase * 0.08f;
            // もう跳ねている観客は、跳ね始めを動かさずに続きを伸ばす (跳ねる途中で位相が飛ばないように)
            if (time >= f.HopTo)
                f.HopFrom = from;
            f.HopTo = Math.Max(f.HopTo, from + len);
            f.Amp = time < f.HopTo ? Math.Max(f.Amp, amp) : amp;
            f.Glow = Math.Max(f.Glow, glow);
        }
    }

    // frogX は世界の X。dead の間は跳ねるのをやめて身をすくめ、dim (0..1) の分だけ暗くなる。
    public static void Draw(R3d r, Color paper, float frogX, bool dead, float dim)
    {
        r.DrawNoShadow(stands, Mat4.Identity(), new Draw3dOpts { Tint = paper });
        var vp = r.ViewProj ?? Mat4.Identity();
        float shade = 1.0f - 0.45f * dim;
        foreach (var f in fans)
        {
            // 画面の外の観客は描かない (縦画面では客席がほとんど写らない)
            var sp = Camera3d.Project(vp, f.At.X, f.At.Y + 0.4f, f.At.Z, 1.0f, 1.0f);
            if (sp == null || sp.Value.X < -0.06f || sp.Value.X > 1.06f || sp.Value.Y < -0.1f || sp.Value.Y > 1.1f)
                continue;
            float y = 0.0f;
            float sy = 1.0f + 0.03f * (float)Math.Sin(time * 2.2f + f.Phase * 6.2832f);
            float glow = 0.0f;
            if (dead)
                sy = 0.9f;
            else if (time > f.HopFrom && time < f.HopTo)
            {
                float env = Math.Min(1.0f, (f.HopTo - time) / 0.25f);
                float beat = (float)Math.Abs(Math.Sin((time - f.HopFrom) * (8.5f + 2.0f * f.Phase)));
                y = f.Amp * env * beat;
                sy = 1.0f + env * (0.3f * beat - 0.14f);
                glow = f.Glow * env;
            }
            float sx = 1.0f / (float)Math.Sqrt(sy);
            float yaw = (float)Math.Atan2(f.At.Z, frogX - f.At.X);
            var model = Mat4.Translate(new Vec3(f.At.X, f.At.Y + y, f.At.Z)) * Mat4.RotateY(yaw)
                * Mat4.Scale(new Vec3(f.Scale * sx, f.Scale * sy, f.Scale * sx));
            var tint = Color.Rgb(paper.R * shade * (1.0f + 1.6f * glow), paper.G * shade * (1.0f + 0.7f * glow), paper.B * shade * (1.0f - 0.55f * glow));
            r.DrawNoShadow(fanMesh, model, new Draw3dOpts { Tint = tint });
        }
    }
}
