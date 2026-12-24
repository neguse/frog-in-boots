// 3D の上に重ねる 2D の表示: 得点、ポップアップ、題名、ゲームオーバー、ショックの閃光。
// 論理の画面 (左上が原点) は高さ 1280 px で、幅は窓の縦横比に合わせて広がる。
// 題名や得点は、左右の中央に置いた 720x1280 px の柱の中に描く。縦画面ではこの柱がちょうど画面になる。

using Lub;
using Lubx;

// 世界の点に付いて浮かび上がる文字。
record struct Popup(string Text, Vec3 At, float Age, float Life, Color Tint, float Scale);

static class Hud
{
    public const int ColW = 720;
    public const int ColH = 1280;
    public static int LW = ColW;

    public const string FontPath = "data/fonts/BebasNeue-Regular.ttf";
    static readonly SpriteBatch batch = new SpriteBatch { Key = "tth/hud", LogicalW = ColW, LogicalH = ColH };
    static readonly Text big = new Text { Key = "tth/bebas_big", Path = FontPath, Px = 128, AtlasSize = 1024 };
    static readonly Text small = new Text { Key = "tth/bebas_small", Path = FontPath, Px = 56, AtlasSize = 512 };
    static readonly Atlas white = new Atlas { Key = "tth/white" };
    static List<Popup> popups = [];
    public static float ScorePunch = 0;

    // 続けて踏んだ時の褒め言葉
    static int praiseK = 0;
    static float praiseAge = 99.0f;
    static Vec3 praiseAt = new Vec3(0, 0, 0);
    static readonly List<string> praiseWords = ["", "", "NICE!", "GREAT!", "AWESOME!", "INSANE!!", "LEGENDARY!!", "FROGTASTIC!!!"];
    static List<Color> praiseColors = [
        Color.Hex(0xFFC83D), Color.Hex(0xFFC83D), Color.Hex(0xFFC83D), Color.Hex(0xFF8A1F), Color.Hex(0xE94FB0), Color.Hex(0x4F7CFF), Color.Hex(0xE8233A), Color.Hex(0x47C266),
    ];

    public static void Praise(int k, Vec3 at)
    {
        praiseK = k;
        praiseAge = 0.0f;
        praiseAt = at;
    }

    public static void DrawPraise(Mat4 vp)
    {
        if (praiseK < 2 || praiseAge > 1.1f)
            return;
        Layer();
        int k = Math.Min(praiseK, praiseWords.Count - 1);
        string word = praiseWords[k];
        float t = praiseAge;
        // 横に潰れて縦に伸びた形から、弾んで元に戻る
        float pop = Stage.EaseOutBack(MathUtil.Saturate(t / 0.22f));
        float sx = 0.6f + 0.4f * pop + 0.25f * Math.Max(0.0f, 1.0f - t / 0.15f);
        float sy = 1.6f - 0.6f * pop;
        float a = t < 0.8f ? 1.0f : 1.0f - (t - 0.8f) / 0.3f;
        float size = 120.0f + 14.0f * Math.Min(k, 7);
        float cy = 470.0f - 30.0f * t;
        // 3 回目からは、カエルから放射状の金の線が走る
        if (praiseK >= 3 && t < 0.4f)
        {
            if (Project(vp, praiseAt) is { } hp)
            {
                int rays = 10 + 2 * Math.Min(praiseK, 8);
                for (int i = 0; i < rays; i++)
                {
                    float ang = 6.2832f * i / rays + praiseK * 0.37f;
                    float r0 = 50.0f + 900.0f * t;
                    float r1 = r0 + 160.0f;
                    Ray(hp.X, hp.Y, ang, r0, r1, 8.0f * (1.0f - t / 0.4f) + 2.0f, new Color(1.0f, 0.8f, 0.25f, 0.85f * (1.0f - t / 0.4f)));
                }
            }
            Layer();
        }
        var c = praiseColors[k];
        Logo.Pop(batch, word, LW * 0.5f, cy, size, sx, sy, new Color(c.R, c.G, c.B, a), new Color(0.07f, 0.07f, 0.09f, a));
        Layer();
        Logo.Pop(batch, $"{praiseK} STOMPS", LW * 0.5f, cy + 64.0f, 52.0f, 1.0f, 1.0f, new Color(1.0f, 1.0f, 1.0f, a), new Color(0.07f, 0.07f, 0.09f, a));
    }

    // 起動した時と、コードを書き換えた時に呼ぶ。
    public static void Build()
    {
        white.SetPixels(4, 4, Lists.Repeat((byte)255, 4 * 4 * 4));
    }

    // 文字と画像を、描かない frame でも宣言する。毎 frame 呼ぶ。font をまだ読めていなければ false。
    public static bool Ensure()
    {
        batch.Ensure();
        white.Ensure();
        big.Ensure();
        small.Ensure();
        Logo.Ensure();
        return big.Ready();
    }

    public static void Clear()
    {
        praiseAge = 99.0f;
        praiseK = 0;
        popups.Clear();
        ScorePunch = 0.0f;
    }

    public static void AddPopup(string text, Vec3 at, float life, Color tint, float scale)
    {
        popups.Add(new Popup(text, at, 0.0f, life, tint, scale));
    }

    public static void Update(float dt)
    {
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var p = popups[i];
            if (p.Age + dt > p.Life)
                popups.RemoveAt(i);
            else
                popups[i] = p with { Age = p.Age + dt, At = new Vec3(p.At.X, p.At.Y + dt * 0.9f, p.At.Z) };
        }
        ScorePunch = Math.Max(0.0f, ScorePunch - dt * 3.0f);
        praiseAge = praiseAge + dt;
    }

    public static Vec3? Project(Mat4 vp, Vec3 w)
    {
        return Camera3d.Project(vp, w, LW, ColH);
    }

    static void Centered(SpriteBatch b, Text f, string s, float cx, float baseline, float scale, Color tint, bool shadow)
    {
        float w = f.Width(s, scale);
        if (shadow)
            f.Draw(b, s, cx - w * 0.5f + 4.0f * scale, baseline + 4.0f * scale, new Color(0.0f, 0.0f, 0.0f, tint.A * 0.25f), scale);
        f.Draw(b, s, cx - w * 0.5f, baseline, tint, scale);
    }

    // px の大きさで描くのに使う font。
    static Text FontOf(float px) => px >= 70.0f ? big : small;

    public static void DrawText(string s, float cx, float baseline, float px, Color tint, bool shadow)
    {
        var f = FontOf(px);
        Centered(batch, f, s, cx, baseline, px / f.Px, tint, shadow);
    }

    public static void Begin()
    {
        var (w, h) = Gfx.Size();
        LW = (int)Math.Round((float)ColH * w / Math.Max(h, 1));
        batch.LogicalW = LW;
        Gfx.BeginPass(new PassOptions { Target = Gfx.MainTex, Load = GfxLoadAction.Load });
        batch.Begin();
    }

    public static void End()
    {
        batch.Flush();
        Gfx.EndPass();
    }

    // 文字の層を一度描き切って、次の層を上に重ねる。
    public static void Layer()
    {
        batch.Flush();
        batch.Begin();
    }

    public static SpriteBatch Batch() => batch;

    public static void Rect(float x, float y, float w, float h, Color c)
    {
        batch.Rect(x, y, w, h, c);
    }

    public static void Disc(float cx, float cy, float r, Color c)
    {
        batch.Disc(cx, cy, r, c);
    }

    // 中心 (cx, cy) から角度 a の向きに、r0 から r1 まで伸びる太さ w の線。
    public static void Ray(float cx, float cy, float a, float r0, float r1, float w, Color c)
    {
        float mid = (r0 + r1) * 0.5f;
        batch.Sprite(white, new Rect(0, 0, 4, 4), cx + Math.Cos(a) * mid, cy + Math.Sin(a) * mid, r1 - r0, w, a, c);
    }

    public static void DrawPopups(Mat4 vp)
    {
        foreach (var p in popups)
        {
            if (Project(vp, p.At) is not { } v)
                continue;
            float k = p.Age / p.Life;
            float pop = k < 0.15f ? 0.6f + 0.4f * Stage.EaseOutBack(k / 0.15f) : 1.0f;
            float a = k < 0.7f ? 1.0f : 1.0f - (k - 0.7f) / 0.3f;
            // 画面の端で切れないよう、文字の幅の分だけ内側に寄せる
            float px = 64.0f * p.Scale * pop;
            var f = FontOf(px);
            float half = f.Width(p.Text, px / f.Px) * 0.5f + 12.0f;
            float x = Math.Clamp(v.X, half, LW - half);
            DrawText(p.Text, x, v.Y, px, new Color(p.Tint.R, p.Tint.G, p.Tint.B, a), true);
        }
    }
}
