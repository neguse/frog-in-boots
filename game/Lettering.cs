// lubx の Text の写しに、横と縦を別の倍率で描く DrawStretch と、文字の横の帯だけを描く DrawSlice を足したもの。
// ロゴの縦に伸びる文字と、その上に重ねるベルトや折り返しに使う。
// 文字の画像を並べる枠 (TextGlyph と TextPage) は、lubx のものをそのまま使う。

using Lub;
using Lubx;

class Lettering
{
    // 資源の key の始まり。
    public required string Key;
    // font の file。
    public required string Path;
    // 1 em の px。
    public required float Px;
    // 文字の画像を置く広さ。一辺の px。足りないと、入らない文字は描かない。
    public required int AtlasSize;

    // 文字を足すたびに 1 枚を GPU に送り直すので、1 枚はこれより大きくしない。
    const int MaxPageSize = 256;
    List<TextPage> pages = [];
    // font に無い文字と、置く所の無かった文字は null。
    Dictionary<int, TextGlyph?> glyphs = [];
    // 続いた 2 文字の間の詰め (em)。
    Dictionary<TextPair, float> kerns = [];
    // 上の 3 つを作った font の版。
    int version = 0;

    // 1 行の幅 (px)。
    public float Width(string s, float scale)
    {
        if (Load() is not { } font)
            return 0;
        float width = 0;
        int? before = null;
        for (int at = 0; at < s.ByteCount(); at = s.NextAt(at))
        {
            int cp = s.CodeAt(at);
            if (Find(font, cp) is not { } glyph)
                continue;
            width += Kern(font, before, cp);
            width += glyph.Advance;
            before = cp;
        }
        return width * scale;
    }

    // 横を sx 倍、縦を sy 倍にして 1 行描く。(x, y) はベースラインの左端。縦に伸ばすと、ベースラインから上へ伸びる。
    public void DrawStretch(SpriteBatch batch, string s, float x, float y, float sx, float sy, Color tint)
    {
        foreach (var placed in Place(s, x, sx))
        {
            var glyph = placed.Glyph;
            var src = glyph.Src;
            batch.Quad(glyph.Page.Atlas, src, placed.Pen + glyph.OffsetX * sx, y + glyph.OffsetY * sy, src.W * sx, src.H * sy, tint);
        }
    }

    // DrawStretch と同じ位置に、各文字の画像の横の帯 (上端を 0、下端を 1 とした v0..v1) だけを描く。
    public void DrawSlice(SpriteBatch batch, string s, float x, float y, float sx, float sy, float v0, float v1, Color tint)
    {
        foreach (var placed in Place(s, x, sx))
        {
            var glyph = placed.Glyph;
            var src = glyph.Src;
            // 画像の中は整数の行で切る
            int r0 = (int)Math.Round(src.H * v0);
            int r1 = Math.Max(r0 + 1, (int)Math.Round(src.H * v1));
            batch.Quad(glyph.Page.Atlas, new Rect(src.X, src.Y + r0, src.W, r1 - r0),
                placed.Pen + glyph.OffsetX * sx, y + (glyph.OffsetY + r0) * sy, src.W * sx, (r1 - r0) * sy, tint);
        }
    }

    // 描かない frame が続いても、次に描く時に GPU に送り直さないように、毎 frame 呼ぶ。
    public void Ensure()
    {
        foreach (var page in pages)
            page.Atlas.Ensure();
    }

    // 画像のある文字と、そのペンの位置。sx は横の倍率。
    List<PlacedGlyph> Place(string s, float x, float sx)
    {
        List<PlacedGlyph> placed = [];
        if (Load() is not { } font)
            return placed;
        float pen = x;
        int? before = null;
        for (int at = 0; at < s.ByteCount(); at = s.NextAt(at))
        {
            int cp = s.CodeAt(at);
            if (Find(font, cp) is not { } glyph)
                continue;
            pen += Kern(font, before, cp) * sx;
            if (glyph.Src.W > 0)
                placed.Add(new PlacedGlyph(glyph, pen));
            pen += glyph.Advance * sx;
            before = cp;
        }
        return placed;
    }

    // font の中身。その frame の間だけ使える。
    Bytes? Load()
    {
        var file = Io.LoadBytes(Path);
        if (file.Data != null && file.Version != version)
        {
            version = file.Version;
            glyphs = [];
            kerns = [];
            pages = [TextPage.Make(Key, Math.Min(AtlasSize, MaxPageSize))];
        }
        Assets.Tell(Path, file.Error);
        return file.Data;
    }

    float Kern(Bytes font, int? before, int cp)
    {
        if (before is not { } left)
            return 0;
        var pair = new TextPair(left, cp);
        float kern = kerns.GetOrNull(pair) ?? Font.Kern(font, left, cp);
        kerns[pair] = kern;
        return kern * Px;
    }

    TextGlyph? Find(Bytes font, int cp)
    {
        if (!glyphs.ContainsKey(cp))
            glyphs[cp] = Render(font, cp);
        return glyphs[cp];
    }

    TextGlyph? Render(Bytes font, int cp)
    {
        if (Font.Glyph(font, cp, Px) is not { } image)
            return null;
        var page = pages[pages.Count - 1];
        var src = page.Add(image);
        int perSide = AtlasSize / page.Size;
        if (src == null && pages.Count < perSide * perSide)
        {
            page = TextPage.Make($"{Key}_{pages.Count}", page.Size);
            src = page.Add(image);
            if (src != null)
                pages.Add(page);
        }
        if (src is not { } place)
        {
            Console.WriteLine($"Lettering: atlas full, glyph dropped: {cp}");
            return null;
        }
        return new TextGlyph { Page = page, Src = place, OffsetX = image.OffsetX, OffsetY = image.OffsetY, Advance = image.Advance };
    }
}

// 1 行の中の 1 文字と、その左端 (ペン) の x。
record struct PlacedGlyph(TextGlyph Glyph, float Pen);
