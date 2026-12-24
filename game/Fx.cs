// 破片と輪の演出。3D の舞台の中に描く。

using Lub;
using Lubx;

record struct Shard(Vec3 P, Vec3 V, Vec3 Axis, float Ang, float Spin, float Size, Color C, float Age, float Life);

record struct Ring(
    Vec3 P,
    float R0,
    float R1,
    Color C,
    float Age,
    float Life,
    // 床に寝かせるか (false なら遊ぶ面に立てる)
    bool Flat);

static class Fx
{
    static List<Shard> shards = [];
    static List<Ring> rings = [];
    static int rng = 0x5bd1e995;
    public static float ShakeAmp = 0;

    static float Rand()
    {
        rng = rng ^ (rng << 13);
        rng = rng ^ ((rng >> 17) & 0x7FFF);
        rng = rng ^ (rng << 5);
        return (rng & 0xffff) / 65536.0f;
    }

    static float Range(float a, float b) => a + (b - a) * Rand();

    public static void Clear()
    {
        shards.Clear();
        rings.Clear();
        ShakeAmp = 0.0f;
    }

    // p から破片を飛ばす。up が大きいほど上へ。
    public static void Burst(Vec3 p, Color c, int count, float speed, float size, float up)
    {
        for (int i = 0; i < count && shards.Count < 160; i++)
        {
            float a = Rand() * 6.2832f;
            float e = Range(-0.3f, 1.0f);
            var dir = new Vec3(Math.Cos(a) * (1.0f - Math.Abs(e)), e + up, Math.Sin(a) * 0.6f * (1.0f - Math.Abs(e)));
            shards.Add(new Shard(p, dir * (speed * Range(0.5f, 1.0f)), new Vec3(Range(-1, 1), Range(-1, 1), Range(-1, 1)).Normalize(),
                Rand() * 6.0f, Range(-14.0f, 14.0f), size * Range(0.6f, 1.2f), c, 0.0f, Range(0.45f, 0.8f)));
        }
    }

    public static void AddRing(Vec3 p, float r0, float r1, Color c, float life, bool flat)
    {
        rings.Add(new Ring(p, r0, r1, c, 0.0f, life, flat));
    }

    public static void Shake(float amp)
    {
        ShakeAmp = Math.Max(ShakeAmp, amp);
    }

    public static Vec3 ShakeOffset()
    {
        if (ShakeAmp <= 0.001f)
            return new Vec3(0, 0, 0);
        return new Vec3(Range(-1, 1) * ShakeAmp, Range(-1, 1) * ShakeAmp, 0.0f);
    }

    public static void Update(float dt)
    {
        for (int i = shards.Count - 1; i >= 0; i--)
        {
            var s = shards[i] with { Age = shards[i].Age + dt };
            if (s.Age >= s.Life)
            {
                shards.RemoveAt(i);
                continue;
            }
            var v = new Vec3(s.V.X * (1.0f - 1.5f * dt), s.V.Y - 18.0f * dt, s.V.Z * (1.0f - 1.5f * dt));
            var p = s.P + v * dt;
            float spin = s.Spin;
            if (p.Y < 0.02f)
            {
                p = new Vec3(p.X, 0.02f, p.Z);
                v = new Vec3(v.X * 0.5f, -v.Y * 0.3f, v.Z * 0.5f);
                spin = spin * 0.5f;
            }
            shards[i] = s with { P = p, V = v, Spin = spin, Ang = s.Ang + spin * dt };
        }
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            var g = rings[i] with { Age = rings[i].Age + dt };
            if (g.Age >= g.Life)
            {
                rings.RemoveAt(i);
                continue;
            }
            rings[i] = g;
        }
        ShakeAmp = Math.Max(0.0f, ShakeAmp - dt * 1.6f);
    }

    public static void Draw(R3d r)
    {
        foreach (var s in shards)
        {
            float k = s.Age / s.Life;
            float size = s.Size * (1.0f - k * k);
            var q = Quat.FromAxisAngle(s.Axis, s.Ang);
            var model = Mat4.Translate(s.P) * q.ToMat4() * Mat4.Scale(Vec3.Splat(size));
            // 破片は影を落とさない (Blend を付けた draw は影の pass に入らない)。描く回数を減らすため。
            r.Draw(Stage.ShardMesh, model, new Draw3dOptions { Tint = s.C, Blend = Blends.Alpha });
        }
        foreach (var g in rings)
        {
            float k = g.Age / g.Life;
            float e = 1.0f - (1.0f - k) * (1.0f - k);
            float rad = g.R0 + (g.R1 - g.R0) * e;
            var rot = g.Flat ? Mat4.Identity : Mat4.RotateX(1.5708f);
            var model = Mat4.Translate(g.P) * rot * Mat4.Scale(new Vec3(rad, 1.0f - 0.7f * k, rad));
            var c = new Color(g.C.R, g.C.G, g.C.B, (1.0f - k) * g.C.A);
            r.Draw(Stage.RingMesh, model, new Draw3dOptions { Tint = c, Blend = Blends.Alpha });
        }
    }
}
