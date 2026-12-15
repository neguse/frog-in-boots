// SDF で組むキャラクターのモデル。どれも足元を原点に、+X を向いて立つ。
// 骨の名前は Stage がアニメーションで引く。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public static class Models
{
    public const int FrogGreen = 0x47C266;
    public const int FrogBelly = 0xE9F2C9;
    public const int EyeWhite = 0xF7F5F0;
    public const int Ink = 0x111216;
    public const int Gold = 0xFFC83D;
    public const int Leather = 0x8B5A2B;
    public const int LeatherDark = 0x4A2E17;
    public const int LeatherLight = 0xB07A45;

    // 殻の色 (Sim の色の並びと同じ)。
    public static List<int> ShellColors = new List<int> { 0x4F7CFF, 0xFF8A1F, 0xE94FB0, 0xE8233A, 0x111216 };

    // 頭の上に飛び出した目。side は -1 が手前 (カメラ側)、1 が奥。瞳は前と外側を向く。
    static SdfNode Eye(float side)
    {
        float z = side * 0.17f;
        var dome = Sdf.Sphere(0.15f).Move(0.12f, 0.62f, z).Paint(FrogGreen, 0.0f, 0.55f);
        var ball = Sdf.Sphere(0.125f).Move(0.17f, 0.67f, z + side * 0.03f).Paint(EyeWhite, 0.0f, 0.25f);
        var pupil = Sdf.Sphere(0.068f).Move(0.25f, 0.69f, z + side * 0.09f).Paint(Ink, 0.0f, 0.15f);
        return dome.Smin(ball, 0.03f).Union(pupil);
    }

    public static SdfNode Frog()
    {
        var body = Sdf.Ellipsoid(0.4f, 0.3f, 0.33f).Move(-0.02f, 0.32f, 0.0f)
            .Smin(Sdf.Ellipsoid(0.26f, 0.22f, 0.27f).Move(0.16f, 0.42f, 0.0f), 0.14f)
            .Paint(FrogGreen, 0.0f, 0.55f);
        var belly = Sdf.Ellipsoid(0.22f, 0.17f, 0.24f).Move(0.18f, 0.26f, 0.0f).Paint(FrogBelly, 0.0f, 0.6f);
        var armL = Sdf.Capsule(new Vec3(0.2f, 0.2f, -0.2f), new Vec3(0.26f, 0.03f, -0.22f), 0.06f).Paint(FrogGreen, 0.0f, 0.55f);
        var armR = Sdf.Capsule(new Vec3(0.2f, 0.2f, 0.2f), new Vec3(0.26f, 0.03f, 0.22f), 0.06f).Paint(FrogGreen, 0.0f, 0.55f);
        var hindL = Sdf.Ellipsoid(0.17f, 0.14f, 0.12f).Move(-0.2f, 0.15f, -0.22f)
            .Smin(Sdf.Ellipsoid(0.13f, 0.035f, 0.07f).Move(-0.06f, 0.03f, -0.27f), 0.05f)
            .Paint(FrogGreen, 0.0f, 0.55f)
            .Bone("leg_l", new Vec3(-0.12f, 0.2f, -0.2f));
        var hindR = Sdf.Ellipsoid(0.17f, 0.14f, 0.12f).Move(-0.2f, 0.15f, 0.22f)
            .Smin(Sdf.Ellipsoid(0.13f, 0.035f, 0.07f).Move(-0.06f, 0.03f, 0.27f), 0.05f)
            .Paint(FrogGreen, 0.0f, 0.55f)
            .Bone("leg_r", new Vec3(-0.12f, 0.2f, 0.2f));
        var eyeL = Eye(-1.0f).Bone("eye_l", new Vec3(0.15f, 0.6f, -0.17f));
        var eyeR = Eye(1.0f).Bone("eye_r", new Vec3(0.15f, 0.6f, 0.17f));
        var trunk = body.Smin(belly, 0.05f).Smin(armL, 0.04f).Smin(armR, 0.04f)
            .Bone("body", new Vec3(0.0f, 0.2f, 0.0f));
        return trunk.Smin(hindL, 0.05f).Smin(hindR, 0.05f).Smin(eyeL, 0.04f).Smin(eyeR, 0.04f);
    }

    public static SdfNode Snail(int kind)
    {
        int shellRgb = ShellColors[kind];
        bool thorny = kind == 4;
        // 体は殻の色を暗くした色。黒は踏めない色だけに使う。
        int bodyRgb = thorny ? Ink : Shade(shellRgb, 2, 5);
        var foot = Sdf.Capsule(new Vec3(-0.44f, 0.1f, 0.0f), new Vec3(0.26f, 0.11f, 0.0f), 0.12f)
            .Paint(bodyRgb, 0.0f, 0.45f)
            .Bone("tail", new Vec3(-0.05f, 0.1f, 0.0f));
        var neck = Sdf.Capsule(new Vec3(0.24f, 0.12f, 0.0f), new Vec3(0.42f, 0.3f, 0.0f), 0.11f)
            .Paint(bodyRgb, 0.0f, 0.45f);
        var stalks = Sdf.Capsule(new Vec3(0.42f, 0.3f, -0.06f), new Vec3(0.5f, 0.6f, -0.12f), 0.035f)
            .Union(Sdf.Capsule(new Vec3(0.42f, 0.3f, 0.06f), new Vec3(0.5f, 0.6f, 0.12f), 0.035f))
            .Paint(bodyRgb, 0.0f, 0.45f);
        var eyes = Sdf.Sphere(0.065f).Move(0.5f, 0.62f, -0.12f).Union(Sdf.Sphere(0.065f).Move(0.5f, 0.62f, 0.12f))
            .Paint(EyeWhite, 0.0f, 0.3f);
        var pupils = Sdf.Sphere(0.035f).Move(0.56f, 0.63f, -0.14f).Union(Sdf.Sphere(0.035f).Move(0.56f, 0.63f, 0.14f))
            .Paint(Ink, 0.0f, 0.2f);
        var head = neck.Smin(stalks, 0.04f).Union(eyes).Union(pupils)
            .Bone("head", new Vec3(0.3f, 0.15f, 0.0f));

        var shellBody = Sdf.Ellipsoid(0.31f, 0.3f, 0.24f).Move(-0.1f, 0.4f, 0.0f).Paint(shellRgb, thorny ? 0.3f : 0.0f, thorny ? 0.35f : 0.32f);
        int groove = thorny ? 0x8A8F98 : Darken(shellRgb);
        // 渦は太めの溝 1 本と、中心の点
        var ring = Sdf.Torus(0.15f, 0.05f).Rotate(new Vec3(1.0f, 0.0f, 0.0f), 1.5708f).Move(-0.1f, 0.4f, 0.0f).Paint(groove);
        var core = Sdf.Sphere(0.08f).Move(-0.1f, 0.4f, -0.24f).Union(Sdf.Sphere(0.08f).Move(-0.1f, 0.4f, 0.24f)).Paint(groove);
        var shell = shellBody.Engrave(ring, 0.035f).Engrave(core, 0.03f);
        if (thorny)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = 0.15f + 2.85f * i / 6.0f;
                float cx = -0.1f + (float)Math.Cos(a) * 0.27f;
                float cy = 0.4f + (float)Math.Sin(a) * 0.27f;
                float tx = -0.1f + (float)Math.Cos(a) * 0.5f;
                float ty = 0.4f + (float)Math.Sin(a) * 0.5f;
                var spike = Sdf.CappedCone(new Vec3(cx, cy, 0.0f), new Vec3(tx, ty, 0.0f), 0.075f, 0.01f).Paint(0xC9CED6, 0.8f, 0.25f);
                shell = shell.Union(spike);
            }
        }
        shell = shell.Bone("shell", new Vec3(-0.1f, 0.18f, 0.0f));
        return foot.Smin(head, 0.05f).Smin(shell, 0.03f);
    }

    // 色の各成分に num / den を掛ける。
    static int Shade(int rgb, int num, int den)
    {
        int r = ((rgb >> 16) & 0xFF) * num / den;
        int g = ((rgb >> 8) & 0xFF) * num / den;
        int b = (rgb & 0xFF) * num / den;
        return (r << 16) | (g << 8) | b;
    }

    static int Darken(int rgb)
    {
        int r = ((rgb >> 16) & 0xFF) * 3 / 5;
        int g = ((rgb >> 8) & 0xFF) * 3 / 5;
        int b = (rgb & 0xFF) * 3 / 5;
        return (r << 16) | (g << 8) | b;
    }

    // 観客: 色を塗っていない小さなカエルの模型。瞳は紙の影の薄い色で、カエルと分かる程度に入れる。骨は持たず、Crowd が全体を動かす。
    public static SdfNode Fan()
    {
        var body = Sdf.Ellipsoid(0.4f, 0.3f, 0.33f).Move(-0.02f, 0.32f, 0.0f)
            .Smin(Sdf.Ellipsoid(0.26f, 0.22f, 0.27f).Move(0.16f, 0.42f, 0.0f), 0.14f);
        var legs = Sdf.Ellipsoid(0.17f, 0.14f, 0.12f).Move(-0.2f, 0.15f, -0.22f)
            .Union(Sdf.Ellipsoid(0.17f, 0.14f, 0.12f).Move(-0.2f, 0.15f, 0.22f));
        var eyes = Sdf.Sphere(0.15f).Move(0.12f, 0.62f, -0.17f).Union(Sdf.Sphere(0.15f).Move(0.12f, 0.62f, 0.17f));
        var pupils = Sdf.Sphere(0.06f).Move(0.25f, 0.68f, -0.24f).Union(Sdf.Sphere(0.06f).Move(0.25f, 0.68f, 0.24f))
            .Paint(Crowd.Shade, 0.0f, 0.6f);
        return body.Smin(legs, 0.05f).Smin(eyes, 0.04f).Paint(Crowd.Plain, 0.0f, 0.7f).Union(pupils);
    }

    // カエルに大きすぎる革の長靴の足元。足首の上端が y = 0.34 で、そこから筒が伸びる。
    public static SdfNode Boot()
    {
        var sole = Sdf.RoundBox(0.27f, 0.035f, 0.14f, 0.03f).Move(0.06f, 0.035f, 0.0f).Paint(LeatherDark, 0.0f, 0.7f);
        var toe = Sdf.Ellipsoid(0.2f, 0.13f, 0.135f).Move(0.13f, 0.12f, 0.0f);
        var ankle = Sdf.RoundedCylinder(0.15f, 0.15f, 0.04f).Move(-0.04f, 0.2f, 0.0f);
        var upper = toe.Smin(ankle, 0.08f).Paint(Leather, 0.0f, 0.6f);
        var buckle = Sdf.RoundBox(0.035f, 0.035f, 0.02f, 0.01f).Move(0.16f, 0.2f, -0.13f).Paint(Gold, 0.6f, 0.3f);
        return sole.Smin(upper, 0.03f).Union(buckle);
    }
}
