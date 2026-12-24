// lubx の Renderer3d の写しに、次の 2 つを足したもの。
//
// - 仕上げの色。AgX の暗い側の範囲を狭めて黒を締め、色ずれ、閃光、彩度をゲームから操作する。
// - 影を受けるが、影を落とさない描画 (DrawNoShadow)。
//
// 光や影などの設定の型と、仕上げのほかの shader は、lubx のものをそのまま使う。

using Lub;
using Lubx;

class R3d
{
    // 資源の key の始まり。
    public required string Key;

    public Renderer3dLight Light = new Renderer3dLight { };
    public Renderer3dSky Sky = new Renderer3dSky { };
    public Renderer3dShadow Shadow = new Renderer3dShadow { };
    public Renderer3dSsao Ssao = new Renderer3dSsao { };
    public Renderer3dBloom Bloom = new Renderer3dBloom { };
    public Renderer3dFog? Fog = null;
    public Color Background = new Color(0.09f, 0.12f, 0.15f);
    // 明るさ (1 増やすごとに 2 倍) と、周辺減光 0..1。
    public float Exposure = 0;
    public float Vignette = 0;

    // トーンマップの黒と白の EV (AgX の log 範囲)。黒を上げるほど暗部が締まる。
    public float BlackEv = -12.47393f;
    public float WhiteEv = 4.026069f;
    // トーンマップの後の彩度の倍率と、締め (pow の指数)。
    public float Saturation = 1.28f;
    public float Contrast = 1.08f;
    // 色ずれの量 (画面の中心からの距離に対する割合)、白い閃光 0..1、灰色化 0..1。
    public float Chroma = 0;
    public float Flash = 0;
    public float Desaturate = 0;

    // 途中の絵を、画面にそのまま出す。
    public Renderer3dDebugView DebugView = Renderer3dDebugView.Off;

    // Begin が決めた view-projection。文字などを、物の映る位置に合わせるのに使う。
    public Mat4 ViewProj = Mat4.Identity;

    static readonly Fill ssaoFill = new Fill { Key = "tth/r3d/ssao", Source = Renderer3dShaders.SsaoFs };
    static readonly Fill brightFill = new Fill { Key = "tth/r3d/bright", Source = Renderer3dShaders.BrightFs };
    static readonly Fill tentFill = new Fill { Key = "tth/r3d/tent", Source = Renderer3dShaders.TentFs };
    static readonly Fill compositeFill = new Fill { Key = "tth/r3d/composite", Source = Renderer3dShaders.CompositeFs };
    static readonly Fill tonemapFill = new Fill { Key = "tth/r3d/tonemap", Source = TonemapFs };
    static readonly Fill fxaaFill = new Fill { Key = "tth/r3d/fxaa", Source = Renderer3dShaders.FxaaFs };
    static readonly Fill plainFill = new Fill { Key = "tth/r3d/plain", Source = Renderer3dShaders.PresentFs };

    Vec3 eye = Vec3.Zero;
    Mat4 proj = Mat4.Identity;
    List<R3dDraw> draws = [];

    // カメラを決めて、描くものを集め始める。
    public void Begin(Camera camera)
    {
        var (w, h) = Gfx.Size();
        eye = camera.Eye;
        proj = Mat4.PerspectiveLh(camera.Fov, (float)Math.Max(w, 1) / Math.Max(h, 1), camera.Near, camera.Far);
        ViewProj = proj * Mat4.LookAtLh(camera.Eye, camera.Target, camera.Up);
        draws = [];
    }

    // mesh を置く。Draw3dOptions の Shader と Textures は見ない。
    public void Draw(Mesh3d mesh, Mat4 model, Draw3dOptions? options = null) => Add(mesh, model, options, true);

    // mesh を置く。影を受けるが、影を落とさない。
    public void DrawNoShadow(Mesh3d mesh, Mat4 model, Draw3dOptions? options = null) => Add(mesh, model, options, false);

    void Add(Mesh3d mesh, Mat4 model, Draw3dOptions? options, bool casts)
    {
        mesh.Ensure();
        if (mesh.Vb is not { } vb || mesh.Ib is not { } ib)
            return;
        var o = options ?? new Draw3dOptions { };
        // 半透明の物は影を落とさない
        draws.Add(new R3dDraw(vb, ib, mesh.IndexCount, mesh.Skinned, model, o.Tint, o.Blend, o.Bones, casts && o.Blend == null));
    }

    // 集めたものを画面に描く。
    public void End()
    {
        var (w, h) = Gfx.Size();
        if (w > 0 && h > 0)
            Render(w, h);
        draws = [];
    }

    void Render(int w, int h)
    {
        var litStatic = Gfx.UseShader($"{Key}/lit_s", Renderer3dShaders.LitStaticVs, Renderer3dShaders.LitFs);
        var litSkinned = Gfx.UseShader($"{Key}/lit_k", Renderer3dShaders.LitSkinnedVs, Renderer3dShaders.LitFs);
        var hdr = Image("hdr", w, h, GfxPixelFormat.Rgba16f);
        var depth = Image("depth", w, h, GfxPixelFormat.Depth32f);
        var shadowMap = Image("sm", Shadow.Size, Shadow.Size, GfxPixelFormat.Depth32f);

        var toLight = LightViewProj();
        if (Shadow.Enabled)
            ShadowPass(shadowMap, toLight);

        Gfx.BeginPass(new PassOptions
        {
            Target = hdr,
            DepthTarget = depth,
            ClearColor = new Color(Linear(Background.R), Linear(Background.G), Linear(Background.B)),
        });
        // 不透明の物を先に、半透明の物を後に描く
        foreach (var d in draws)
        {
            if (d.Blend == null)
                DrawLit(d, toLight, shadowMap, d.Skinned ? litSkinned : litStatic);
        }
        foreach (var d in draws)
        {
            if (d.Blend != null)
                DrawLit(d, toLight, shadowMap, d.Skinned ? litSkinned : litStatic);
        }
        Gfx.EndPass();

        // 深度から view の位置を戻すための値
        var fromDepth = new Vec4(proj.M00, proj.M11, proj.M22, proj.M23);
        TextureRef? ao = Ssao.Enabled ? SsaoPass(depth, fromDepth, Math.Max(1, w / 2), Math.Max(1, h / 2)) : null;
        TextureRef? bloom = Bloom.Enabled ? BloomPass(hdr, w, h) : null;

        var post = Image("post", w, h, GfxPixelFormat.Rgba16f);
        var pixel = new Vec4(1.0f / w, 1.0f / h, 0, 0);
        compositeFill.Draw(post, [
            new Binding("scene", hdr),
            new Binding("ao_tex", ao ?? hdr),
            new Binding("bloom_tex", bloom ?? hdr),
            new Binding("depth_tex", depth),
            new Binding("pp", fromDepth),
            new Binding("en", new Vec4(ao != null ? 1 : 0, bloom != null ? Bloom.Strength : 0, Fog != null ? 1 : 0, 0)),
            new Binding("fog_col", Fog is { } fog
                ? new Vec4(Linear(fog.Color.R), Linear(fog.Color.G), Linear(fog.Color.B), fog.Density) : Vec4.Zero),
            // 輪郭線は引かない
            new Binding("ol", new Vec4(0, 0, 0, 1)),
            new Binding("px", pixel),
        ]);

        var ldr = Image("ldr", w, h, GfxPixelFormat.Rgba8);
        tonemapFill.Draw(ldr, [
            new Binding("scene", post),
            new Binding("grade", new Vec4(Exposure, Vignette, 1, h)),
            new Binding("look", new Vec4(BlackEv, WhiteEv, Saturation, Contrast)),
            new Binding("fx", new Vec4(Chroma, Flash, Desaturate, 0)),
        ]);

        var debug = DebugView switch
        {
            Renderer3dDebugView.Off => null,
            Renderer3dDebugView.Ao => ao,
            Renderer3dDebugView.Bloom => bloom,
            Renderer3dDebugView.Hdr => hdr,
        };
        // 途中の絵を出す shader は 1 frame 目に使わないので、書き出す時だけ宣言しておく
        if (App.Exporting())
            _ = plainFill.Ready();
        if (debug is { } shown)
            plainFill.Draw(Gfx.MainTex, [new Binding("scene", shown)]);
        else
            fxaaFill.Draw(Gfx.MainTex, [new Binding("scene", ldr), new Binding("px", pixel)]);
    }

    TextureRef Image(string name, int w, int h, GfxPixelFormat format) =>
        Assets.RenderTarget($"{Key}/{name}", w, h, format);

    void ShadowPass(TextureRef shadowMap, Mat4 toLight)
    {
        var forStatic = Gfx.UseShader($"{Key}/sh_s", Renderer3dShaders.ShadowStaticVs, Renderer3dShaders.ShadowFs);
        var forSkinned = Gfx.UseShader($"{Key}/sh_k", Renderer3dShaders.ShadowSkinnedVs, Renderer3dShaders.ShadowFs);
        Gfx.BeginPass(new PassOptions { DepthTarget = shadowMap });
        foreach (var d in draws)
        {
            if (!d.Casts)
                continue;
            List<Binding> bindings = [
                new Binding("verts", d.Vb),
                new Binding("indices", d.Ib),
                new Binding("light_mvp", toLight),
                new Binding("model", d.Model),
            ];
            if (d.Skinned)
                bindings.Add(new Binding("bones", d.Bones ?? RestingBones()));
            Gfx.Draw(d.Skinned ? forSkinned : forStatic, d.Count, bindings, new DrawOptions { Cull = GfxCull.None });
        }
        Gfx.EndPass();
    }

    void DrawLit(R3dDraw d, Mat4 toLight, TextureRef shadowMap, ShaderRef shader)
    {
        var dir = LightDir();
        List<Binding> bindings = [
            new Binding("verts", d.Vb),
            new Binding("indices", d.Ib),
            new Binding("shadow_map", shadowMap),
            new Binding("mvp", ViewProj * d.Model),
            new Binding("model", d.Model),
            new Binding("light_mvp", toLight),
            new Binding("tint", d.Tint),
            new Binding("light_dir", new Vec4(dir.X, dir.Y, dir.Z, 0)),
            new Binding("light_col", new Vec4(
                Light.Color.R * Light.Intensity, Light.Color.G * Light.Intensity, Light.Color.B * Light.Intensity, 0)),
            new Binding("sky_col", new Vec4(Sky.Top.R, Sky.Top.G, Sky.Top.B, Sky.Intensity)),
            new Binding("ground_col", new Vec4(Sky.Bottom.R, Sky.Bottom.G, Sky.Bottom.B, 0)),
            new Binding("cam_pos", new Vec4(eye.X, eye.Y, eye.Z, 0)),
            new Binding("shadow_p", new Vec4(1.0f / Shadow.Size, Shadow.Bias, Shadow.Enabled ? 1 : 0, 0)),
        ];
        if (d.Skinned)
            bindings.Add(new Binding("bones", d.Bones ?? RestingBones()));
        Gfx.Draw(shader, d.Count, bindings,
            new DrawOptions { Cull = GfxCull.None, Blend = d.Blend, DepthWrite = d.Blend == null });
    }

    // 物と物の近くの暗さを、半分の大きさの絵に描く。
    TextureRef SsaoPass(TextureRef depth, Vec4 fromDepth, int w, int h)
    {
        var ao = Image("ao", w, h, GfxPixelFormat.R8);
        ssaoFill.Draw(ao, [
            new Binding("depth_tex", depth),
            new Binding("pp", fromDepth),
            new Binding("ao_p", new Vec4(Ssao.Radius, Ssao.Strength, 1.0f / w, 1.0f / h)),
        ]);
        return ao;
    }

    // 明るい所を取り出して段々に縮め、逆の順に足し戻す。画面が小さすぎれば null。
    TextureRef? BloomPass(TextureRef hdr, int w, int h)
    {
        List<TextureRef> steps = [];
        // 各段の 1 px の大きさ
        List<Vec2> pixels = [];
        int stepW = w / 2;
        int stepH = h / 2;
        while (steps.Count < 4 && stepW >= 8 && stepH >= 8)
        {
            steps.Add(Image($"bl{steps.Count}", stepW, stepH, GfxPixelFormat.Rgba16f));
            pixels.Add(new Vec2(1.0f / stepW, 1.0f / stepH));
            stepW = stepW / 2;
            stepH = stepH / 2;
        }
        if (steps.Count == 0)
            return null;
        brightFill.Draw(steps[0], [new Binding("scene", hdr), new Binding("bl", new Vec4(Bloom.Threshold, 0.5f, 0, 0))]);
        for (int i = 1; i < steps.Count; i++)
            tentFill.Draw(steps[i], [new Binding("scene", steps[i - 1]), new Binding("st", new Vec4(pixels[i - 1].X, pixels[i - 1].Y, 1, 0))]);
        for (int i = steps.Count - 1; i > 0; i--)
        {
            tentFill.Draw(steps[i - 1], [new Binding("scene", steps[i]), new Binding("st", new Vec4(pixels[i].X, pixels[i].Y, 0.7f, 0))],
                blend: Blends.Additive);
        }
        return steps[0];
    }

    Vec3 LightDir()
    {
        float length = Light.Dir.Length();
        return length > 1e-6f ? Light.Dir * (1.0f / length) : Light.Dir;
    }

    // world から shadow map へ。光は Shadow.Center を遠くから見て、左右と上下に Shadow.Extent ずつ写す。
    Mat4 LightViewProj()
    {
        var dir = LightDir();
        float distance = Shadow.Extent * 1.6f;
        // 真上からの光では、y は画面の上にならない
        var up = Math.Abs(dir.Y) > 0.99f ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0);
        return Mat4.OrthoLh(Shadow.Extent * 2.0f, Shadow.Extent * 2.0f, 0.1f, distance * 2.0f)
            * Mat4.LookAtLh(Shadow.Center + dir * distance, Shadow.Center, up);
    }

    static List<float> RestingBones() => Bones.Pack(null, bone => null);

    // 色は sRGB で受け取り、光は linear で足す。
    static float Linear(float srgb) => Math.Pow(srgb, 2.2f);

    // AgX (minimal fit)。HDR → display。
    const string TonemapFs = """
        LUB_TEXTURE2D(scene);
        struct FsU {
          float4 grade; // x = exposure (stops), y = vignette, z = dither, w = 画面高
          float4 look;  // x = 黒の EV、y = 白の EV、z = 彩度、w = 締め (pow)
          float4 fx;    // x = 色ずれ (画面幅に対する割合)、y = 閃光 0..1、z = 灰色化 0..1
        };
        ConstantBuffer<FsU> f;
        struct FSIn {
          float2 uv : TEXCOORD0;
        };

        float3 agx_contrast(float3 x) {
          float3 x2 = x * x;
          float3 x4 = x2 * x2;
          return 15.5f * x4 * x2 - 40.14f * x4 * x + 31.96f * x4 - 6.868f * x2 * x +
                 0.4298f * x2 + 0.1191f * x - 0.00232f;
        }

        [shader("fragment")] float4 fs_main(FSIn i) : SV_Target {
          // 色ずれ: 画面の中心から外へ向かって、赤と青を逆にずらす
          float2 dc = i.uv - 0.5f;
          float2 ca = dc * f.fx.x;
          float3 c = float3(LUB_SAMPLE_LOD(scene, i.uv + ca).r, LUB_SAMPLE_LOD(scene, i.uv).g, LUB_SAMPLE_LOD(scene, i.uv - ca).b);
          c *= exp2(f.grade.x);
          // AgX inset matrix
          float3 v = float3(0.842479f * c.r + 0.0784336f * c.g + 0.0792237f * c.b,
                            0.0423282f * c.r + 0.878468f * c.g + 0.0791661f * c.b,
                            0.0423756f * c.r + 0.0784336f * c.g + 0.879142f * c.b);
          // log2 encode
          float min_ev = f.look.x;
          float max_ev = f.look.y;
          v = clamp(log2(max(v, 1e-10f)), min_ev, max_ev);
          v = (v - min_ev) / (max_ev - min_ev);
          v = agx_contrast(v);
          // outset matrix
          float3 o = float3(1.19688f * v.r - 0.0980209f * v.g - 0.0990297f * v.b,
                            -0.0528968f * v.r + 1.15190f * v.g - 0.0989612f * v.b,
                            -0.0529716f * v.r - 0.0980434f * v.g + 1.15107f * v.b);
          o = saturate(o);
          // punchy look: わずかな締め + 彩度戻し (AgX は素だと眠い)
          o = pow(o, float3(f.look.w, f.look.w, f.look.w));
          float lum = dot(o, float3(0.2126f, 0.7152f, 0.0722f));
          o = lum + (o - lum) * f.look.z * (1.0f - f.fx.z);
          o = saturate(o);
          o = lerp(o, float3(1.0f, 1.0f, 1.0f), f.fx.y);
          // vignette (grade.y = 強度)
          float2 d2 = i.uv - 0.5f;
          o *= 1.0f - dot(d2, d2) * 2.0f * f.grade.y;
          // triangular dither (grade.z = 1 で on)。
          // 座標ハッシュなので決定的。
          float h = frac(sin(dot(i.uv * f.grade.w, float2(12.9898f, 78.233f))) * 43758.5453f);
          o += (h - 0.5f) * (2.0f / 255.0f) * f.grade.z;
          return float4(saturate(o), 1.0f);
        }
        """;
}

// Draw が覚えた 1 つ。
record struct R3dDraw(
    BufferRef Vb, BufferRef Ib, int Count, bool Skinned, Mat4 Model, Color Tint, Blend? Blend, List<float>? Bones, bool Casts);
