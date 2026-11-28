// lubx の Text を写し、横と縦を別の倍率で描く DrawStretch を足したもの (ロゴの、縦に伸びる文字に使う)。
// atlas の枠 (TextGlyph / TextPage) は lubx のものをそのまま使う。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public class Lettering
{
    /// <summary>1em のピクセル数 (コンストラクタ指定)。
    /// </summary>
    public float Px;

    /// <summary>ベースラインから上端まで (px、正)。
    /// 読み取り専用。
    /// </summary>
    public float Ascent;

    /// <summary>ベースラインから下端まで (px、負)。
    /// 読み取り専用。
    /// </summary>
    public float Descent;

    /// <summary>行送り (px)。
    /// 読み取り専用。
    /// </summary>
    public float LineHeight;

    private string ttfPath;
    private string key;
    // atlas は一辺 PageSize までの page に分ける (glyph を足したときの upload を page 1 枚分にする)
    private const int PageSize = 256;
    private int pageSize;
    private int maxPages;
    private List<TextPage> pages = new List<TextPage>();
    private Dictionary<int, TextGlyph> glyphs =
        new Dictionary<int, TextGlyph>();
    private Dictionary<int, bool> missing = new Dictionary<int, bool>();

    /// <summary>ttfPath は Io.LoadBytes で読める font file の path (呼び出しの時点で ready であること)。
    /// atlasSize 省略で 256。
    /// </summary>
    public Lettering(string key, string ttfPath, float px, int? atlasSize = null)
    {
        this.ttfPath = ttfPath;
        this.key = key;
        this.Px = px;
        int size = atlasSize ?? 256;
        // atlasSize 四方と同じだけの glyph を、一辺 PageSize までの page に分けて持つ
        pageSize = Math.Min(size, PageSize);
        maxPages = (size / pageSize) * (size / pageSize);
        var m = Font.Metrics(Ttf());
        Ascent = m.Ascent * px;
        Descent = m.Descent * px;
        LineHeight = (m.Ascent - m.Descent + m.LineGap) * px;
        pages.Add(new TextPage(key, pageSize));
    }

    // font の byte 列は frame 有効の view なので、使うたびに cache から引く
    private Bytes Ttf()
    {
        Io.LoadBytes(ttfPath, out var b, out _, out _, out _);
        return b!;
    }

    // 前の文字 → 次の文字 → kerning (font の単位)。glyph と同じく初めて出た組だけ font から引く
    // (font の data は frame 有効の view なので持てず、引くたびに読み直すと確保になる)
    private readonly Dictionary<int, Dictionary<int, float>> kerns = new Dictionary<int, Dictionary<int, float>>();

    private float Kern(int prev, int cp)
    {
        if (!kerns.TryGetValue(prev, out var row))
        {
            row = new Dictionary<int, float>();
            kerns[prev] = row;
        }
        if (!row.TryGetValue(cp, out var k))
        {
            k = Font.Kern(Ttf(), prev, cp);
            row[cp] = k;
        }
        return k;
    }

    private TextGlyph? EnsureGlyph(int cp)
    {
        if (glyphs.TryGetValue(cp, out var cached))
            return cached;
        if (missing.ContainsKey(cp))
            return null;
        var gb = Font.Glyph(Ttf(), cp, Px);
        if (gb == null)
        {
            missing[cp] = true;
            return null;
        }
        int u = 0;
        int v = 0;
        var page = pages[pages.Count - 1];
        if (gb.Bytes != null && gb.W > 0 && gb.H > 0)
        {
            if (page.PenX + gb.W + 1 > pageSize)
            {
                page.PenX = 1;
                page.PenY += page.RowH + 1;
                page.RowH = 0;
            }
            if (page.PenY + gb.H + 1 > pageSize)
            {
                if (pages.Count >= maxPages || gb.W + 2 > pageSize || gb.H + 2 > pageSize)
                {
                    Console.WriteLine(
                        "lubx.Text: atlas full, glyph dropped: " + cp);
                    missing[cp] = true;
                    return null;
                }
                page = new TextPage(key + "_" + pages.Count, pageSize);
                pages.Add(page);
            }
            u = page.PenX;
            v = page.PenY;
            int src = 0;
            for (int row = 0; row < gb.H; row++)
            {
                int dst = ((v + row) * pageSize + u) * 4;
                for (int i = 0; i < gb.W; i++)
                {
                    int a = gb.Bytes!.Get(src);
                    src++;
                    page.Pixels[dst] = 255;
                    page.Pixels[dst + 1] = 255;
                    page.Pixels[dst + 2] = 255;
                    page.Pixels[dst + 3] = a;
                    dst += 4;
                }
            }
            page.PenX += gb.W + 1;
            if (gb.H > page.RowH)
                page.RowH = gb.H;
            page.Atlas.UpdatePixels(page.Pixels);
        }
        var g = new TextGlyph
        {
            U = u,
            V = v,
            W = gb.W,
            H = gb.H,
            Xoff = gb.Xoff,
            Yoff = gb.Yoff,
            Advance = gb.Advance,
            Src = new Rect(u, v, gb.W, gb.H),
            Page = pages.Count - 1,
        };
        glyphs[cp] = g;
        return g;
    }

    /// <summary>1行の描画幅 (px)。
    /// scale 省略で 1.0。
    /// </summary>
    public float Width(string s, float? scale = null)
    {
        var sum = 0.0f;
        var prev = -1;
        foreach (var r in s.EnumerateRunes())
        {
            var cp = r.Value;
            var g = EnsureGlyph(cp);
            if (g == null)
                continue;
            if (prev >= 0)
                sum += Kern(prev, cp) * Px;
            sum += g.Advance;
            prev = cp;
        }
        return sum * (scale ?? 1.0f);
    }

    /// <summary>1行描く。
    /// (x, y) はベースライン左端 (論理 px、左上原点)。
    /// scale 省略で 1.0。
    /// </summary>
    public void Draw(SpriteBatch batch, string s, float x, float y,
        Color? tint = null, float? scale = null)
    {
        float sc = scale ?? 1.0f;
        var pen = x;
        var prev = -1;
        foreach (var r in s.EnumerateRunes())
        {
            var cp = r.Value;
            var g = EnsureGlyph(cp);
            if (g == null)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * sc;
            if (g.W > 0)
                batch.Quad(pages[g.Page].Atlas, g.Src,
                    pen + g.Xoff * sc, y + g.Yoff * sc, g.W * sc, g.H * sc,
                    tint);
            pen += g.Advance * sc;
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
        foreach (var r in s.EnumerateRunes())
        {
            var cp = r.Value;
            var g = EnsureGlyph(cp);
            if (g == null)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * sx;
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
        foreach (var r in s.EnumerateRunes())
        {
            var cp = r.Value;
            var g = EnsureGlyph(cp);
            if (g == null)
                continue;
            if (prev >= 0)
                pen += Kern(prev, cp) * Px * sx;
            if (g.W > 0 && g.H > 0)
            {
                // atlas の中は整数の行で切る
                int r0 = (int)Math.Round(g.H * v0);
                int r1 = Math.Max(r0 + 1, (int)Math.Round(g.H * v1));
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
        var g = EnsureGlyph(cp);
        if (g == null)
            return 0;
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
        var g = EnsureGlyph(cp);
        return g == null ? 0 : g.Advance;
    }
}
