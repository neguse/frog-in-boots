// SDF で組むキャラクターのモデル。どれも足元を原点に、+X を向いて立つ。
// 骨の名前は Stage がアニメーションで引く。

using Lub;
using Lubx;

static class Models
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
    public static List<int> ShellColors = [0x4F7CFF, 0xFF8A1F, 0xE94FB0, 0xE8233A, 0x111216];

    // 頭の上に飛び出した目。side は -1 が手前 (カメラ側)、1 が奥。瞳は前と外側を向く。
    static SdfShape Eye(float side)
    {
        float z = side * 0.17f;
        SdfShape dome = Sdf.Sphere(0.15f).Move(new Vec3(0.12f, 0.62f, z)).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f);
        SdfShape ball = Sdf.Sphere(0.125f).Move(new Vec3(0.17f, 0.67f, z + side * 0.03f)).Paint(Color.Hex(EyeWhite), 0.0f, 0.25f);
        SdfShape pupil = Sdf.Sphere(0.068f).Move(new Vec3(0.25f, 0.69f, z + side * 0.09f)).Paint(Color.Hex(Ink), 0.0f, 0.15f);
        return dome.Smin(ball, 0.03f).Union(pupil);
    }

    public static SdfShape Frog()
    {
        SdfShape body = Sdf.Ellipsoid(new Vec3(0.4f, 0.3f, 0.33f)).Move(new Vec3(-0.02f, 0.32f, 0.0f))
            .Smin(Sdf.Ellipsoid(new Vec3(0.26f, 0.22f, 0.27f)).Move(new Vec3(0.16f, 0.42f, 0.0f)), 0.14f).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f);
        SdfShape belly = Sdf.Ellipsoid(new Vec3(0.22f, 0.17f, 0.24f)).Move(new Vec3(0.18f, 0.26f, 0.0f)).Paint(Color.Hex(FrogBelly), 0.0f, 0.6f);
        SdfShape armL = Sdf.Capsule(new Vec3(0.2f, 0.2f, -0.2f), new Vec3(0.26f, 0.03f, -0.22f), 0.06f).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f);
        SdfShape armR = Sdf.Capsule(new Vec3(0.2f, 0.2f, 0.2f), new Vec3(0.26f, 0.03f, 0.22f), 0.06f).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f);
        SdfShape hindL = Sdf.Ellipsoid(new Vec3(0.17f, 0.14f, 0.12f)).Move(new Vec3(-0.2f, 0.15f, -0.22f))
            .Smin(Sdf.Ellipsoid(new Vec3(0.13f, 0.035f, 0.07f)).Move(new Vec3(-0.06f, 0.03f, -0.27f)), 0.05f).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f)
            .Bone("leg_l", new Vec3(-0.12f, 0.2f, -0.2f));
        SdfShape hindR = Sdf.Ellipsoid(new Vec3(0.17f, 0.14f, 0.12f)).Move(new Vec3(-0.2f, 0.15f, 0.22f))
            .Smin(Sdf.Ellipsoid(new Vec3(0.13f, 0.035f, 0.07f)).Move(new Vec3(-0.06f, 0.03f, 0.27f)), 0.05f).Paint(Color.Hex(FrogGreen), 0.0f, 0.55f)
            .Bone("leg_r", new Vec3(-0.12f, 0.2f, 0.2f));
        SdfShape eyeL = Eye(-1.0f).Bone("eye_l", new Vec3(0.15f, 0.6f, -0.17f));
        SdfShape eyeR = Eye(1.0f).Bone("eye_r", new Vec3(0.15f, 0.6f, 0.17f));
        SdfShape trunk = body.Smin(belly, 0.05f).Smin(armL, 0.04f).Smin(armR, 0.04f)
            .Bone("body", new Vec3(0.0f, 0.2f, 0.0f));
        return trunk.Smin(hindL, 0.05f).Smin(hindR, 0.05f).Smin(eyeL, 0.04f).Smin(eyeR, 0.04f);
    }

    public static SdfShape Snail(int kind)
    {
        int shellRgb = ShellColors[kind];
        bool thorny = kind == 4;
        // 体は殻の色を暗くした色。黒は踏めない色だけに使う。
        int bodyRgb = thorny ? Ink : Shade(shellRgb, 2, 5);
        SdfShape foot = Sdf.Capsule(new Vec3(-0.44f, 0.1f, 0.0f), new Vec3(0.26f, 0.11f, 0.0f), 0.12f).Paint(Color.Hex(bodyRgb), 0.0f, 0.45f)
            .Bone("tail", new Vec3(-0.05f, 0.1f, 0.0f));
        SdfShape neck = Sdf.Capsule(new Vec3(0.24f, 0.12f, 0.0f), new Vec3(0.42f, 0.3f, 0.0f), 0.11f).Paint(Color.Hex(bodyRgb), 0.0f, 0.45f);
        SdfShape stalks = Sdf.Capsule(new Vec3(0.42f, 0.3f, -0.06f), new Vec3(0.5f, 0.6f, -0.12f), 0.035f)
            .Union(Sdf.Capsule(new Vec3(0.42f, 0.3f, 0.06f), new Vec3(0.5f, 0.6f, 0.12f), 0.035f)).Paint(Color.Hex(bodyRgb), 0.0f, 0.45f);
        SdfShape eyes = Sdf.Sphere(0.065f).Move(new Vec3(0.5f, 0.62f, -0.12f)).Union(Sdf.Sphere(0.065f).Move(new Vec3(0.5f, 0.62f, 0.12f))).Paint(Color.Hex(EyeWhite), 0.0f, 0.3f);
        SdfShape pupils = Sdf.Sphere(0.035f).Move(new Vec3(0.56f, 0.63f, -0.14f)).Union(Sdf.Sphere(0.035f).Move(new Vec3(0.56f, 0.63f, 0.14f))).Paint(Color.Hex(Ink), 0.0f, 0.2f);
        SdfShape head = neck.Smin(stalks, 0.04f).Union(eyes).Union(pupils)
            .Bone("head", new Vec3(0.3f, 0.15f, 0.0f));

        SdfShape shellBody = Sdf.Ellipsoid(new Vec3(0.31f, 0.3f, 0.24f)).Move(new Vec3(-0.1f, 0.4f, 0.0f)).Paint(Color.Hex(shellRgb), thorny ? 0.3f : 0.0f,
            thorny ? 0.35f : 0.32f);
        int groove = thorny ? 0x8A8F98 : Darken(shellRgb);
        // 渦は太めの溝 1 本と、中心の点
        SdfShape ring = Sdf.Torus(0.15f, 0.05f).Rotate(new Vec3(1.0f, 0.0f, 0.0f), 1.5708f).Move(new Vec3(-0.1f, 0.4f, 0.0f)).Paint(Color.Hex(groove));
        SdfShape core = Sdf.Sphere(0.08f).Move(new Vec3(-0.1f, 0.4f, -0.24f)).Union(Sdf.Sphere(0.08f).Move(new Vec3(-0.1f, 0.4f, 0.24f))).Paint(Color.Hex(groove));
        SdfShape shell = shellBody.Engrave(ring, 0.035f).Engrave(core, 0.03f);
        if (thorny)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = 0.15f + 2.85f * i / 6.0f;
                float cx = -0.1f + Math.Cos(a) * 0.27f;
                float cy = 0.4f + Math.Sin(a) * 0.27f;
                float tx = -0.1f + Math.Cos(a) * 0.5f;
                float ty = 0.4f + Math.Sin(a) * 0.5f;
                SdfShape spike = Sdf.CappedCone(new Vec3(cx, cy, 0.0f), new Vec3(tx, ty, 0.0f), 0.075f, 0.01f).Paint(Color.Hex(0xC9CED6), 0.8f, 0.25f);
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
    public static SdfShape Fan()
    {
        SdfShape body = Sdf.Ellipsoid(new Vec3(0.4f, 0.3f, 0.33f)).Move(new Vec3(-0.02f, 0.32f, 0.0f))
            .Smin(Sdf.Ellipsoid(new Vec3(0.26f, 0.22f, 0.27f)).Move(new Vec3(0.16f, 0.42f, 0.0f)), 0.14f);
        SdfShape legs = Sdf.Ellipsoid(new Vec3(0.17f, 0.14f, 0.12f)).Move(new Vec3(-0.2f, 0.15f, -0.22f))
            .Union(Sdf.Ellipsoid(new Vec3(0.17f, 0.14f, 0.12f)).Move(new Vec3(-0.2f, 0.15f, 0.22f)));
        SdfShape eyes = Sdf.Sphere(0.15f).Move(new Vec3(0.12f, 0.62f, -0.17f)).Union(Sdf.Sphere(0.15f).Move(new Vec3(0.12f, 0.62f, 0.17f)));
        SdfShape pupils = Sdf.Sphere(0.06f).Move(new Vec3(0.25f, 0.68f, -0.24f)).Union(Sdf.Sphere(0.06f).Move(new Vec3(0.25f, 0.68f, 0.24f))).Paint(Color.Hex(Crowd.Shade), 0.0f, 0.6f);
        return body.Smin(legs, 0.05f).Smin(eyes, 0.04f).Paint(Color.Hex(Crowd.Plain), 0.0f, 0.7f).Union(pupils);
    }

    // カエルに大きすぎる革の長靴の足元。足首の上端が y = 0.34 で、そこから筒が伸びる。
    public static SdfShape Boot()
    {
        SdfShape sole = Sdf.RoundBox(new Vec3(0.27f, 0.035f, 0.14f), 0.03f).Move(new Vec3(0.06f, 0.035f, 0.0f)).Paint(Color.Hex(LeatherDark), 0.0f, 0.7f);
        SdfShape toe = Sdf.Ellipsoid(new Vec3(0.2f, 0.13f, 0.135f)).Move(new Vec3(0.13f, 0.12f, 0.0f));
        SdfShape ankle = Sdf.RoundedCylinder(0.15f, 0.15f, 0.04f).Move(new Vec3(-0.04f, 0.2f, 0.0f));
        SdfShape upper = toe.Smin(ankle, 0.08f).Paint(Color.Hex(Leather), 0.0f, 0.6f);
        SdfShape buckle = Sdf.RoundBox(new Vec3(0.035f, 0.035f, 0.02f), 0.01f).Move(new Vec3(0.16f, 0.2f, -0.13f)).Paint(Color.Hex(Gold), 0.6f, 0.3f);
        return sole.Smin(upper, 0.03f).Union(buckle);
    }
}
