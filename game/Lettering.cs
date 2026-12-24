// lubx の Text を写し、横と縦を別の倍率で描く DrawStretch を足したもの (ロゴの、縦に伸びる文字に使う)。
// atlas の枠 (TextGlyph / TextPage) は lubx のものをそのまま使う。

using Lub;
using Lubx;

class Lettering
{
    /// <summary>1em のピクセル数 (コンストラクタ指定)。
    /// </summary>
    public required float Px;

    /// <summary>ベースラインから上端まで (px、正)。
    /// 読み取り専用。
    /// </summary>
    public float Ascent = 0;

    /// <summary>ベースラインから下端まで (px、負)。
    /// 読み取り専用。
    /// </summary>
    public float Descent = 0;

    /// <summary>行送り (px)。
    /// 読み取り専用。
    /// </summary>
    public float LineHeight = 0;

    public required string TtfPath;
    public required string Key;
    // atlas は一辺 PageSize までの page に分ける (glyph を足したときの upload を page 1 枚分にする)
    const int PageSize = 256;
    public required int PageSizeValue;
    public required int MaxPages;
    List<TextPage> pages = [];
    Dictionary<int, TextGlyph> glyphs =
        [];
    Dictionary<int, bool> missing = [];

    /// <summary>ttfPath は Io.LoadBytes で読める font file の path (呼び出しの時点で ready であること)。
    /// atlasSize 省略で 256。
    /// </summary>
    public static Lettering Make(string key, string ttfPath, float px, int atlasSize = 256)
    {
        // atlasSize 四方と同じだけの glyph を、一辺 PageSize までの page に分けて持つ
        var pageSize = Math.Min(atlasSize, PageSize);
        var lettering = new Lettering
        {
            TtfPath = ttfPath,
            Key = key,
            Px = px,
            PageSizeValue = pageSize,
            MaxPages = (atlasSize / pageSize) * (atlasSize / pageSize),
        };
        var m = Font.Metrics(lettering.Ttf()) ?? throw new Exception("no m");
        // TODO(tcs): nothing shows that m is there
        lettering.Ascent = m.Ascent * px;
        lettering.Descent = m.Descent * px;
        lettering.LineHeight = (m.Ascent - m.Descent + m.LineGap) * px;
        lettering.pages.Add(TextPage.Make(key, pageSize));
        return lettering;
    }

    // font の byte 列は frame 有効の view なので、使うたびに cache から引く
    Bytes Ttf()
    {
        var b = Io.LoadBytes(TtfPath).Data ?? throw new Exception("no b");
        return b;
    }

    // 前の文字 → 次の文字 → kerning (font の単位)。glyph と同じく初めて出た組だけ font から引く
    // (font の data は frame 有効の view なので持てず、引くたびに読み直すと確保になる)
    Dictionary<int, Dictionary<int, float>> kerns = [];

    float Kern(int prev, int cp)
    {
        var rowOrNull = kerns.GetOrNull(prev);
        if (rowOrNull == null)
        {
            Dictionary<int, float> r = [];
            rowOrNull = r;
            kerns[prev] = r;
        }
        var row = rowOrNull ?? throw new Exception("no row");
        var kOrNull = row.GetOrNull(cp);
        if (kOrNull == null)
        {
            var kNow = Font.Kern(Ttf(), prev, cp);
            kOrNull = kNow;
            row[cp] = kNow;
        }
        var k = kOrNull ?? throw new Exception("no k");
        return k;
    }

    TextGlyph? EnsureGlyph(int cp)
    {
        if (glyphs.GetOrNull(cp) is { } cached)
            return cached;
        if (missing.ContainsKey(cp))
            return null;
        if (Font.Glyph(Ttf(), cp, Px) is not { } gb)
        {
            missing[cp] = true;
            return null;
        }
        int u = 0;
        int v = 0;
        var page = pages[pages.Count - 1];
        var bytes = gb.Coverage;
        if (gb.Width > 0 && gb.Height > 0)
        {
            // TODO(tcs): PenX of TextPage is gone
            if (page.PenX + gb.Width + 1 > PageSizeValue)
            {
                // TODO(tcs): PenX of TextPage is gone
                page.PenX = 1;
                // TODO(tcs): PenY of TextPage is gone
                // TODO(tcs): RowH of TextPage is gone
                page.PenY += page.RowH + 1;
                // TODO(tcs): RowH of TextPage is gone
                page.RowH = 0;
            }
            // TODO(tcs): PenY of TextPage is gone
            if (page.PenY + gb.Height + 1 > PageSizeValue)
            {
                if (pages.Count >= MaxPages || gb.Width + 2 > PageSizeValue || gb.Height + 2 > PageSizeValue)
                {
                    Console.WriteLine(
                        $"lubx.Text: atlas full, glyph dropped: {cp}");
                    missing[cp] = true;
                    return null;
                }
                page = TextPage.Make($"{Key}_{pages.Count}", PageSizeValue);
                pages.Add(page);
            }
            // TODO(tcs): PenX of TextPage is gone
            u = page.PenX;
            // TODO(tcs): PenY of TextPage is gone
            v = page.PenY;
            int src = 0;
            for (int row = 0; row < gb.Height; row++)
            {
                int dst = ((v + row) * PageSizeValue + u) * 4;
                for (int i = 0; i < gb.Width; i++)
                {
                    int a = bytes.At(src);
                    src++;
                    page.Pixels[dst] = 255;
                    page.Pixels[dst + 1] = 255;
                    page.Pixels[dst + 2] = 255;
                    page.Pixels[dst + 3] = (byte)a;
                    dst += 4;
                }
            }
            // TODO(tcs): PenX of TextPage is gone
            page.PenX += gb.Width + 1;
            // TODO(tcs): RowH of TextPage is gone
            if (gb.Height > page.RowH)
                page.RowH = gb.Height;
            page.Atlas.SetPixels(page.Atlas.W, page.Atlas.H, page.Pixels);
        }
        // TODO(tcs): U of TextGlyph is gone
        // TODO(tcs): V of TextGlyph is gone
        // TODO(tcs): W of TextGlyph is gone
        // TODO(tcs): H of TextGlyph is gone
        // TODO(tcs): Xoff of TextGlyph is gone
        // TODO(tcs): Yoff of TextGlyph is gone
        var g = new TextGlyph {
            U = u,
            V = v,
            W = gb.Width,
            H = gb.Height,
            Xoff = gb.OffsetX,
            Yoff = gb.OffsetY,
            Advance = gb.Advance,
            Src = new Rect(u, v, gb.Width, gb.Height),
            Page = pages.Count - 1,
        };
        glyphs[cp] = g;
        return g;
    }

    /// <summary>1行の描画幅 (px)。
    /// scale 省略で 1.0。
    /// </summary>
    public float Width(string s, float scale = 1)
    {
        var sum = 0.0f;
        var prev = -1;
        foreach (var r in s.Chars())
        {
            var cp = r.CodeAt(0);
            if (EnsureGlyph(cp) is not { } g)
                continue;
            if (prev >= 0)
                sum += Kern(prev, cp) * Px;
            sum += g.Advance;
            prev = cp;
        }
        return sum * scale;
    }

    /// <summary>1行描く。
    /// (x, y) はベースライン左端 (論理 px、左上原点)。
    /// scale 省略で 1.0。
    /// </summary>
    public void Draw(SpriteBatch batch, string s, float x, float y,
        Color? tint = null, float scale = 1)
    {
        var pen = x;
        var prev = -1;
        foreach (var r in s.Chars())
        {
            var cp = r.CodeAt(0);
            if (EnsureGlyph(cp) is not { } g)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * scale;
            // TODO(tcs): W of TextGlyph is gone
            // TODO(tcs): Xoff of TextGlyph is gone
            // TODO(tcs): Yoff of TextGlyph is gone
            // TODO(tcs): H of TextGlyph is gone
            if (g.W > 0)
                batch.Quad(pages[g.Page].Atlas, g.Src,
                    pen + g.Xoff * scale, y + g.Yoff * scale, g.W * scale, g.H * scale,
                    tint);
            pen += g.Advance * scale;
            prev = cp;
        }
    }

    /// <summary>横を sx 倍、縦を sy 倍にして 1 行描く。
    /// (x, y) はベースライン左端 (論理 px、左上原点)。縦に伸ばすと、ベースラインから上へ伸びる。
    /// </summary>
    public void DrawStretch(SpriteBatch batch, string s, float x, float y, float sx, float sy, Color? tint = null)
    {
        var pen = x;
        var prev = -1;
        foreach (var r in s.Chars())
        {
            var cp = r.CodeAt(0);
            if (EnsureGlyph(cp) is not { } g)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * sx;
            // TODO(tcs): W of TextGlyph is gone
            // TODO(tcs): Xoff of TextGlyph is gone
            // TODO(tcs): Yoff of TextGlyph is gone
            // TODO(tcs): H of TextGlyph is gone
            if (g.W > 0)
                batch.Quad(pages[g.Page].Atlas, g.Src,
                    pen + g.Xoff * sx, y + g.Yoff * sy, g.W * sx, g.H * sy, tint);
            pen += g.Advance * sx;
            prev = cp;
        }
    }

    /// <summary>DrawStretch と同じ位置に、各文字の画像の縦の帯 (上端を 0、下端を 1 とした v0..v1) だけを描く。
    /// 文字の線の上にだけ色の帯を重ねる (ロゴの、長靴のベルトや折り返し)。
    /// </summary>
    public void DrawSlice(SpriteBatch batch, string s, float x, float y, float sx, float sy, float v0, float v1, Color? tint = null)
    {
        var pen = x;
        var prev = -1;
        foreach (var r in s.Chars())
        {
            var cp = r.CodeAt(0);
            if (EnsureGlyph(cp) is not { } g)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * sx;
            // TODO(tcs): W of TextGlyph is gone
            // TODO(tcs): H of TextGlyph is gone
            if (g.W > 0 && g.H > 0)
            {
                // atlas の中は整数の行で切る
                // TODO(tcs): H of TextGlyph is gone
                int r0 = (int)Math.Round(g.H * v0);
                // TODO(tcs): H of TextGlyph is gone
                int r1 = Math.Max(r0 + 1, (int)Math.Round(g.H * v1));
                // TODO(tcs): W of TextGlyph is gone
                // TODO(tcs): Xoff of TextGlyph is gone
                // TODO(tcs): Yoff of TextGlyph is gone
                batch.Quad(pages[g.Page].Atlas, new Rect(g.Src.X, g.Src.Y + r0, g.W, r1 - r0),
                    pen + g.Xoff * sx, y + (g.Yoff + r0) * sy, g.W * sx, (r1 - r0) * sy, tint);
            }
            pen += g.Advance * sx;
            prev = cp;
        }
    }

    /// <summary>codepoint 1 文字を、kerning を足さずに描く。
    /// (x, y) はベースライン左端 (論理 px、左上原点)。
    /// 返り値は送り幅 (px)。font に無い文字は描かずに 0。
    /// 文字を自分で並べる呼び出し側 (等幅の桁など) が、文字列の分解を省くための口。
    /// </summary>
    public float DrawGlyph(SpriteBatch batch, int cp, float x, float y,
        Color? tint = null)
    {
        if (EnsureGlyph(cp) is not { } g)
            return 0;
        // TODO(tcs): W of TextGlyph is gone
        // TODO(tcs): Xoff of TextGlyph is gone
        // TODO(tcs): Yoff of TextGlyph is gone
        // TODO(tcs): H of TextGlyph is gone
        if (g.W > 0)
            batch.Quad(pages[g.Page].Atlas, g.Src, x + g.Xoff, y + g.Yoff, g.W, g.H, tint);
        return g.Advance;
    }

    /// <summary>atlas の page の texture を宣言し直す。
    /// lub は宣言の途切れた texture を捨てるので、描かない frame が続いても次に描くときに upload し直さないよう、毎 frame 呼ぶ。
    /// </summary>
    public void Ensure()
    {
        foreach (var p in pages)
            p.Atlas.Ensure();
    }

    /// <summary>codepoint 1 文字の送り幅 (px)。font に無い文字は 0。
    /// </summary>
    public float GlyphAdvance(int cp)
    {
        return EnsureGlyph(cp) is { } g ? g.Advance : 0;
    }
}
