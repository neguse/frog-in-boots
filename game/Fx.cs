// 破片と輪の演出。Renderer3d に描く。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public struct Shard
{
    public Vec3 P;
    public Vec3 V;
    public Vec3 Axis;
    public float Ang;
    public float Spin;
    public float Size;
    public Color C;
    public float Age;
    public float Life;
}

public struct Ring
{
    public Vec3 P;
    public float R0;
    public float R1;
    public Color C;
    public float Age;
    public float Life;
    // 床に寝かせるか (false なら遊ぶ面に立てる)
    public bool Flat;
}

public static class Fx
{
    static List<Shard> shards = new List<Shard>();
    static List<Ring> rings = new List<Ring>();
    static int rng = 0x5bd1e995;
    public static float ShakeAmp;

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
            var dir = new Vec3((float)Math.Cos(a) * (1.0f - Math.Abs(e)), e + up, (float)Math.Sin(a) * 0.6f * (1.0f - Math.Abs(e)));
            var s = new Shard();
            s.P = p;
            s.V = dir * (speed * Range(0.5f, 1.0f));
            s.Axis = new Vec3(Range(-1, 1), Range(-1, 1), Range(-1, 1)).Normalize();
            s.Ang = Rand() * 6.0f;
            s.Spin = Range(-14.0f, 14.0f);
            s.Size = size * Range(0.6f, 1.2f);
            s.C = c;
            s.Life = Range(0.45f, 0.8f);
            shards.Add(s);
        }
    }

    public static void AddRing(Vec3 p, float r0, float r1, Color c, float life, bool flat)
    {
        var g = new Ring();
        g.P = p;
        g.R0 = r0;
        g.R1 = r1;
        g.C = c;
        g.Life = life;
        g.Flat = flat;
        rings.Add(g);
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
            var s = shards[i];
            s.Age = s.Age + dt;
            if (s.Age >= s.Life)
            {
                shards.RemoveAt(i);
                continue;
            }
            s.V = new Vec3(s.V.X * (1.0f - 1.5f * dt), s.V.Y - 18.0f * dt, s.V.Z * (1.0f - 1.5f * dt));
            s.P = s.P + s.V * dt;
            if (s.P.Y < 0.02f)
            {
                s.P = new Vec3(s.P.X, 0.02f, s.P.Z);
                s.V = new Vec3(s.V.X * 0.5f, -s.V.Y * 0.3f, s.V.Z * 0.5f);
                s.Spin = s.Spin * 0.5f;
            }
            s.Ang = s.Ang + s.Spin * dt;
            shards[i] = s;
        }
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            var g = rings[i];
            g.Age = g.Age + dt;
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
            var model = Mat4.Translate(s.P) * Mat4.FromQuat(q) * Mat4.Scale(Vec3.Splat(size));
            // 破片は影を落とさない (Blend を付けた draw は影の pass に入らない)。描く回数を減らすため。
            r.Draw(Stage.ShardMesh, model, new Draw3dOpts { Tint = s.C, Blend = Blends.Alpha });
        }
        foreach (var g in rings)
        {
            float k = g.Age / g.Life;
            float e = 1.0f - (1.0f - k) * (1.0f - k);
            float rad = g.R0 + (g.R1 - g.R0) * e;
            var rot = g.Flat ? Mat4.Identity() : Mat4.RotateX(1.5708f);
            var model = Mat4.Translate(g.P) * rot * Mat4.Scale(new Vec3(rad, 1.0f - 0.7f * k, rad));
            var c = Color.Rgb(g.C.R, g.C.G, g.C.B, (1.0f - k) * g.C.A);
            r.Draw(Stage.RingMesh, model, new Draw3dOpts { Tint = c, Blend = Blends.Alpha });
        }
    }
}
