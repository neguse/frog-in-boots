// 手続きで組むメッシュ: 床から奥の壁へ曲面でつながるホリゾント、天井のトゲ、袖の塔、破片。
// 色は頂点色に焼き、Renderer3d の Tint は白のまま描くか、白い頂点色に Tint を掛けて使う。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public sealed class MeshBuilder
{
    List<float> pos = new List<float>();
    List<float> nrm = new List<float>();
    List<float> col = new List<float>();
    List<float> mr = new List<float>();
    List<int> idx = new List<int>();

    public static Vec3 Rgb(int rgb) =>
        new Vec3(((rgb >> 16) & 0xFF) / 255.0f, ((rgb >> 8) & 0xFF) / 255.0f, (rgb & 0xFF) / 255.0f);

    public int Vertex(Vec3 p, Vec3 n, Vec3 c, float metal, float rough)
    {
        int i = pos.Count / 3;
        pos.Add(p.X);
        pos.Add(p.Y);
        pos.Add(p.Z);
        nrm.Add(n.X);
        nrm.Add(n.Y);
        nrm.Add(n.Z);
        col.Add(c.X);
        col.Add(c.Y);
        col.Add(c.Z);
        mr.Add(metal);
        mr.Add(rough);
        return i;
    }

    // 平らな三角形。表は a, b, c が時計回りに見える側 (左手系)。
    public void Tri(Vec3 a, Vec3 b, Vec3 c, Vec3 color, float metal, float rough)
    {
        var n = (b - a).Cross(c - a).Normalize();
        int i0 = Vertex(a, n, color, metal, rough);
        int i1 = Vertex(b, n, color, metal, rough);
        int i2 = Vertex(c, n, color, metal, rough);
        idx.Add(i0);
        idx.Add(i1);
        idx.Add(i2);
    }

    public void Quad(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 color, float metal, float rough)
    {
        Tri(a, b, c, color, metal, rough);
        Tri(a, c, d, color, metal, rough);
    }

    public void Index(int a, int b, int c)
    {
        idx.Add(a);
        idx.Add(b);
        idx.Add(c);
    }

    // 軸に沿った箱。
    public void Box(Vec3 lo, Vec3 hi, Vec3 color, float metal, float rough)
    {
        var p000 = new Vec3(lo.X, lo.Y, lo.Z);
        var p100 = new Vec3(hi.X, lo.Y, lo.Z);
        var p010 = new Vec3(lo.X, hi.Y, lo.Z);
        var p110 = new Vec3(hi.X, hi.Y, lo.Z);
        var p001 = new Vec3(lo.X, lo.Y, hi.Z);
        var p101 = new Vec3(hi.X, lo.Y, hi.Z);
        var p011 = new Vec3(lo.X, hi.Y, hi.Z);
        var p111 = new Vec3(hi.X, hi.Y, hi.Z);
        Quad(p000, p010, p110, p100, color, metal, rough);
        Quad(p101, p111, p011, p001, color, metal, rough);
        Quad(p001, p011, p010, p000, color, metal, rough);
        Quad(p100, p110, p111, p101, color, metal, rough);
        Quad(p010, p011, p111, p110, color, metal, rough);
        Quad(p001, p000, p100, p101, color, metal, rough);
    }

    public MeshData Build()
    {
        return new MeshData
        {
            Positions = pos,
            Normals = nrm,
            Colors = col,
            MetalRough = mr,
            Indices = idx,
            VertCount = pos.Count / 3,
            IndexCount = idx.Count,
        };
    }
}

public static class Meshes
{
    public const int Paper = 0xEDE8DF;
    public const int Ink = 0x111216;

    // 床 (y = 0) が手前の縁 front から奥へ続き、半径 r の曲面で奥の壁へ立ち上がる。
    public static MeshData Cyclorama(float halfW, float front, float back, float r, float top)
    {
        var b = new MeshBuilder();
        var c = MeshBuilder.Rgb(Paper);
        // 断面 (z, y, 法線 z, 法線 y) の列
        var prof = new List<float>();
        prof.Add(front); prof.Add(0.0f); prof.Add(0.0f); prof.Add(1.0f);
        prof.Add(back); prof.Add(0.0f); prof.Add(0.0f); prof.Add(1.0f);
        int seg = 16;
        for (int i = 1; i <= seg; i++)
        {
            float a = (float)Math.PI * 0.5f * i / seg;
            float z = back + (float)Math.Sin(a) * r;
            float y = r - (float)Math.Cos(a) * r;
            prof.Add(z); prof.Add(y); prof.Add(-(float)Math.Sin(a)); prof.Add((float)Math.Cos(a));
        }
        prof.Add(back + r); prof.Add(top); prof.Add(-1.0f); prof.Add(0.0f);
        int rows = prof.Count / 4;
        int cols = 24;
        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i <= cols; i++)
            {
                float x = -halfW + 2.0f * halfW * i / cols;
                b.Vertex(new Vec3(x, prof[j * 4 + 1], prof[j * 4]), new Vec3(0.0f, prof[j * 4 + 3], prof[j * 4 + 2]), c, 0.0f, 0.9f);
            }
        }
        for (int j = 0; j + 1 < rows; j++)
        {
            for (int i = 0; i < cols; i++)
            {
                int a0 = j * (cols + 1) + i;
                int a1 = a0 + 1;
                int b0 = a0 + cols + 1;
                int b1 = b0 + 1;
                b.Index(a0, b0, b1);
                b.Index(a0, b1, a1);
            }
        }
        // 手前の縁の厚み
        b.Quad(new Vec3(-halfW, -0.35f, front), new Vec3(-halfW, 0.0f, front), new Vec3(halfW, 0.0f, front), new Vec3(halfW, -0.35f, front),
            MeshBuilder.Rgb(0xD9D2C6), 0.0f, 0.9f);
        return b.Build();
    }

    // 天井の梁と、下を向いた四角錐のトゲの列。トゲの先は y = tipY。梁は beamHalfW まで、トゲは spikeHalfW まで並ぶ。
    public static MeshData SpikeRow(float beamHalfW, float spikeHalfW, float tipY, float spikeH, float pitch, float beamH)
    {
        var b = new MeshBuilder();
        var ink = MeshBuilder.Rgb(Ink);
        float baseY = tipY + spikeH;
        b.Box(new Vec3(-beamHalfW, baseY, -0.45f), new Vec3(beamHalfW, baseY + beamH, 0.45f), ink, 0.0f, 0.6f);
        float hs = pitch * 0.5f;
        int count = (int)Math.Floor(spikeHalfW * 2.0f / pitch);
        for (int n = 0; n < count; n++)
        {
            float x = (n - (count - 1) * 0.5f) * pitch;
            for (int row = -1; row <= 1; row += 2)
            {
                float zc = row * 0.2f;
                var tip = new Vec3(x, tipY, zc);
                var p0 = new Vec3(x - hs, baseY, zc - 0.2f);
                var p1 = new Vec3(x + hs, baseY, zc - 0.2f);
                var p2 = new Vec3(x + hs, baseY, zc + 0.2f);
                var p3 = new Vec3(x - hs, baseY, zc + 0.2f);
                b.Tri(p0, p1, tip, ink, 0.2f, 0.45f);
                b.Tri(p1, p2, tip, ink, 0.2f, 0.45f);
                b.Tri(p2, p3, tip, ink, 0.2f, 0.45f);
                b.Tri(p3, p0, tip, ink, 0.2f, 0.45f);
            }
        }
        return b.Build();
    }

    // 袖の塔: 遊ぶ面の両端に立つ紙の白の塔 (x = ±inner から ±outer まで、高さ top)。
    // 足元に、かたつむりが通る横向きの穴 (奥行き ±holeZ、高さ holeY) が開く。
    public static MeshData Wings(float inner, float outer, float halfZ, float top, float holeZ, float holeY)
    {
        var b = new MeshBuilder();
        var c = MeshBuilder.Rgb(Paper);
        for (int side = -1; side <= 1; side += 2)
        {
            float x0 = side < 0 ? -outer : inner;
            float x1 = side < 0 ? -inner : outer;
            b.Box(new Vec3(x0, 0.0f, -halfZ), new Vec3(x1, holeY, -holeZ), c, 0.0f, 0.9f);
            b.Box(new Vec3(x0, 0.0f, holeZ), new Vec3(x1, holeY, halfZ), c, 0.0f, 0.9f);
            b.Box(new Vec3(x0, holeY, -halfZ), new Vec3(x1, top, halfZ), c, 0.0f, 0.9f);
        }
        return b.Build();
    }

    // 破片: 原点を中心にした、辺がおよそ 1 の平たい三角柱。白い頂点色に Tint を掛けて使う。
    public static MeshData Shard()
    {
        var b = new MeshBuilder();
        var w = new Vec3(1.0f, 1.0f, 1.0f);
        var a0 = new Vec3(-0.5f, -0.3f, -0.12f);
        var b0 = new Vec3(0.5f, -0.3f, -0.12f);
        var c0 = new Vec3(0.0f, 0.55f, -0.12f);
        var a1 = new Vec3(-0.5f, -0.3f, 0.12f);
        var b1 = new Vec3(0.5f, -0.3f, 0.12f);
        var c1 = new Vec3(0.0f, 0.55f, 0.12f);
        b.Tri(a0, c0, b0, w, 0.1f, 0.4f);
        b.Tri(a1, b1, c1, w, 0.1f, 0.4f);
        b.Quad(a0, a1, c1, c0, w, 0.1f, 0.4f);
        b.Quad(c0, c1, b1, b0, w, 0.1f, 0.4f);
        b.Quad(b0, b1, a1, a0, w, 0.1f, 0.4f);
        return b.Build();
    }
}
