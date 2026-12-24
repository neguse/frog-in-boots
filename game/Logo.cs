// 題名のロゴ。
//
//   FROG     炭の黒。金の影をずらして重ねる
//   — IN —   金の小さな文字
//   BOOTS    革の茶の文字を縦に伸ばし、文字の線の上に折り返し、金のベルト 2 本、靴底の帯を重ねて、伸びた長靴に見せる
//
// どの SpriteBatch にも、どの大きさでも描けるよう、中心と上端と倍率を受ける。

using Lub;
using Lubx;

static class Logo
{
    const string FontPath = "data/fonts/BebasNeue-Regular.ttf";
    const float Px = 200.0f;
    // Bebas Neue の大文字の高さ (em に対する割合)
    const float Cap = 0.7f;

    static Lettering? type = null;

    public static void Load()
    {
        var t = type ?? Lettering.Make("tth/logo", FontPath, Px, 1024);
        type = t;
        t.Ensure();
    }

    static Color Rgb(int rgb, float a) => new Color(((rgb >> 16) & 0xFF) / 255.0f, ((rgb >> 8) & 0xFF) / 255.0f, (rgb & 0xFF) / 255.0f, a);

    // cx は中心、top は FROG の上端、s は倍率 (1 で FROG の文字の高さが 140 px)、grow は BOOTS の伸び (0..1 で、1 を超えてもよい)、a は不透明度。
    // 描いた BOOTS のベースラインの y を返す。
    public static float Draw(SpriteBatch b, float cx, float top, float s, float grow, float a)
    {
        var t = type ?? throw new Exception("no type");
        float cap = Px * Cap * s;
        var ink = Rgb(Models.Ink, a);
        var gold = Rgb(Models.Gold, a);
        var leather = Rgb(Models.Leather, a);
        var dark = Rgb(Models.LeatherDark, a);

        // FROG
        float wFrog = t.Width("FROG", s);
        float yFrog = top + cap;
        t.DrawStretch(b, "FROG", cx - wFrog * 0.5f + 8.0f * s, yFrog + 8.0f * s, s, s, gold);
        t.DrawStretch(b, "FROG", cx - wFrog * 0.5f, yFrog, s, s, ink);

        // — IN —
        float si = s * 0.32f;
        float wIn = t.Width("IN", si);
        float yIn = yFrog + 22.0f * s + Px * Cap * si;
        t.DrawStretch(b, "IN", cx - wIn * 0.5f, yIn, si, si, gold);

        // BOOTS: 縦に伸びる
        float sy = s * (1.0f + 0.55f * grow);
        float bootH = Px * Cap * sy;
        float wBoots = t.Width("BOOTS", s);
        float yBoots = yIn + 20.0f * s + bootH;
        float x0 = cx - wBoots * 0.5f;
        t.DrawStretch(b, "BOOTS", x0 + 6.0f * s, yBoots + 6.0f * s, s, sy, dark);
        t.DrawStretch(b, "BOOTS", x0, yBoots, s, sy, leather);

        // 文字の線の上にだけ、折り返し (上端)、金のベルト 2 本、靴底 (下端) の帯を重ねる
        t.DrawSlice(b, "BOOTS", x0, yBoots, s, sy, 0.0f, 0.15f, Rgb(Models.LeatherLight, a));
        t.DrawSlice(b, "BOOTS", x0, yBoots, s, sy, 0.15f, 0.19f, dark);
        t.DrawSlice(b, "BOOTS", x0, yBoots, s, sy, 0.42f, 0.48f, gold);
        t.DrawSlice(b, "BOOTS", x0, yBoots, s, sy, 0.66f, 0.72f, gold);
        t.DrawSlice(b, "BOOTS", x0, yBoots, s, sy, 0.9f, 1.0f, dark);

        // IN の両側の線
        b.Rect(cx - wIn * 0.5f - 70.0f * s, yIn - Px * Cap * si * 0.5f - 2.0f * s, 52.0f * s, 4.0f * s, gold);
        b.Rect(cx + wIn * 0.5f + 18.0f * s, yIn - Px * Cap * si * 0.5f - 2.0f * s, 52.0f * s, 4.0f * s, gold);
        return yBoots;
    }

    // 縁取りした大きな 1 行。横を sx 倍、縦を sy 倍にして弾ませる (褒め言葉)。baseline はベースライン、px は文字の em の大きさ。
    public static void Pop(SpriteBatch b, string text, float cx, float baseline, float px, float sx, float sy, Color fill, Color edge)
    {
        var t = type ?? throw new Exception("no type");
        float scx = px / Px * sx;
        float scy = px / Px * sy;
        float w = t.Width(text, scx);
        float x = cx - w * 0.5f;
        // 縦の伸びは、文字の中心を軸にする
        float y = baseline + Px * Cap * (scy - px / Px) * 0.5f;
        float o = Math.Max(3.0f, px * 0.045f);
        for (int i = 0; i < 8; i++)
        {
            float ang = 0.785398f * i;
            t.DrawStretch(b, text, x + Math.Cos(ang) * o, y + Math.Sin(ang) * o, scx, scy, edge);
        }
        t.DrawStretch(b, text, x + o * 0.6f, y + o * 1.6f, scx, scy, edge);
        t.DrawStretch(b, text, x, y, scx, scy, fill);
    }

    // 副題などの小さな 1 行 (ロゴと同じ書体)。cy はベースライン、px は文字の em の大きさ。
    public static void Line(SpriteBatch b, string text, float cx, float baseline, float px, Color c)
    {
        var t = type ?? throw new Exception("no type");
        float sc = px / Px;
        float w = t.Width(text, sc);
        t.DrawStretch(b, text, cx - w * 0.5f, baseline, sc, sc, c);
    }
}
