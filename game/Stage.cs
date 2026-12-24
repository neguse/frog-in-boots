// 3D の舞台。Sim の状態を、白いホリゾントの上の模型として描く。
// 座標: Sim の x (0..Width) は世界の X = x - Width / 2、Sim の y は世界の Y、遊ぶ面は Z = 0。カメラは -Z 側から見る。
// 遊ぶ面 (世界の X が ±4.5) の両端に袖の塔が立ち、その外側が客席 (Crowd)。横長の画面では塔と客席まで写る。

using Lub;
using Lubx;

// かたつむりごとの見た目の状態 (Sim には持たせない)。
class SnailVis
{
    public float Phase = 0;
    public float Stop = 0;
    public float Born = 0;
    public float Glow = 0;
}

static class Stage
{
    public static R3d? R = null;
    static bool built = false;
    public static Mesh3d? FrogMesh = null;
    public static Mesh3d? BootMesh = null;
    static Mesh3d? cyclo = null;
    static Mesh3d? plinth = null;
    static Mesh3d? spikes = null;
    static Mesh3d? wings = null;
    // 舞台 (ホリゾントと台) の半幅。どの縦横比の画面でも端が写らない広さにする。
    const float StageHalfW = 44.0f;
    // 袖の塔は x = ±WingInner から ±WingOuter まで。かたつむりは塔の足元の穴の中に現れ、そこから遊ぶ面へ出てくる。
    const float WingInner = 4.8f;
    const float WingOuter = 5.6f;
    public static Mesh3d? ShardMesh = null;
    public static Mesh3d? RingMesh = null;
    public static Mesh3d? Ball = null;
    static Mesh3d? cyl = null;
    // 太陽と月の円 (大きく写るので角を細かくする)
    static Mesh3d? disc = null;
    static List<Mesh3d> snails = [];
    static Dictionary<int, SnailVis> vis = [];
    static List<float> path = [];

    // カエルの見た目の状態
    public static float SquashX = 1.0f;
    public static float SquashY = 1.0f;
    static float squashVx = 0;
    static float squashVy = 0;
    static float blink = 0;
    static float blinkIn = 2.0f;
    public static float Time = 0;
    public static Vec3 Shake = new Vec3(0, 0, 0);
    // 続けて踏んだ時に、カメラが一瞬寄る量 (画角を縮める割合)。すぐ 0 に戻る。
    public static float ZoomPunch = 0;
    // 死んだ瞬間の見せ方: ぶつかった相手 (トゲなら -1) だけを赤く脈打たせ、ほかのかたつむりを暗くする (Dim 0..1)。カエルは目を見開く。
    public static int KillerId = -2;
    public static float Dim = 0;
    public static bool Shocked = false;
    // 空中で押している (踏めば高く跳ねる構え)。カエルが脚を縮めて、少し光る。
    public static bool AirHold = false;
    // カメラが寄る先 (世界の座標)。寄った分だけ、狙いをここへずらす。
    public static Vec3 ZoomFocus = new Vec3(0, 0, 0);

    // 規則の tick の間を補間して描く (60 Hz より速い画面で動きを滑らかにする)。
    // Snapshot は tick を進める直前に呼び、Alpha は前の tick から今の tick までの割合。
    public static float Alpha = 1.0f;
    static float prevFX = 0;
    static float prevFY = 0;
    static Dictionary<int, float> prevX = [];

    public static void Snapshot(Sim s)
    {
        prevFX = s.FX;
        prevFY = s.FY;
        prevX.Clear();
        foreach (var sn in s.Snails)
            prevX[sn.Id] = sn.X;
    }

    static float Lerp(float a, float b) => a + (b - a) * Alpha;

    // 見た目だけ、進む向きで奥行きの列を分ける (右へ進むものは奥、左へ進むものは手前)。すれ違う 2 匹が重なって 1 匹に見えないように。
    public static float Lane(Snail sn) => sn.Dir > 0 ? 0.28f : -0.28f;

    static float SnailX(Snail sn) => prevX.GetOrNull(sn.Id) is { } px ? Lerp(px, sn.X) : sn.X;

    public static float Half(SimParams p) => p.Width * 0.5f;
    public static float Wx(SimParams p, float x) => x - p.Width * 0.5f;

    public static void Build()
    {
        if (built)
            return;
        R = new R3d { Key = "tth/r3d" };
        var frogMesh = new Mesh3d { Key = "tth/frog" };
        FrogMesh = frogMesh;
        frogMesh.SetSdf(Models.Frog(), 64);
        var bootMesh = new Mesh3d { Key = "tth/boot" };
        BootMesh = bootMesh;
        bootMesh.SetSdf(Models.Boot(), 40);
        snails.Clear();
        for (int k = 0; k < Models.ShellColors.Count; k++)
        {
            var m = new Mesh3d { Key = $"tth/snail{k}" };
            m.SetSdf(Models.Snail(k), 64);
            snails.Add(m);
        }
        var p = new Mesh3d { Key = "tth/plinth" };
        plinth = p;
        var pb = new MeshBuilder { };
        pb.Box(new Vec3(-StageHalfW, -6.0f, -2.6f), new Vec3(StageHalfW, -0.35f, 7.0f), MeshBuilder.Rgb(Models.Ink), 0.0f, 0.7f);
        p.SetData(pb.Build());
        var c = new Mesh3d { Key = "tth/cyclo" };
        cyclo = c;
        c.SetData(Meshes.Cyclorama(StageHalfW, -2.6f, 3.0f, 4.5f, 40.0f));
        // 梁は塔の上に載り、トゲは塔の間にだけ並ぶ
        var s = new Mesh3d { Key = "tth/spikes" };
        spikes = s;
        s.SetData(Meshes.SpikeRow(WingOuter, WingInner, 10.25f, 0.42f, 0.38f, 0.5f));
        var w = new Mesh3d { Key = "tth/wings" };
        wings = w;
        w.SetData(Meshes.Wings(WingInner, WingOuter, 0.95f, 10.67f, 0.62f, 1.25f));
        Crowd.Build();
        var shardMesh = new Mesh3d { Key = "tth/shard" };
        ShardMesh = shardMesh;
        shardMesh.SetData(Meshes.Shard());
        var ringMesh = new Mesh3d { Key = "tth/ring" };
        RingMesh = ringMesh;
        ringMesh.SetSdf(Sdf.Torus(1.0f, 0.06f).Paint(Color.Hex(0xFFFFFF)), 72);
        var ball = new Mesh3d { Key = "tth/ball" };
        Ball = ball;
        ball.SetParts([Shapes.Sphere(Vec3.Zero, 1, Color.White, 10, 16)]);
        var cylNow = new Mesh3d { Key = "tth/cyl" };
        cyl = cylNow;
        cylNow.SetParts([Shapes.Cylinder(Vec3.Zero, 1, 1, Color.White, 20)]);
        var d = new Mesh3d { Key = "tth/disc" };
        disc = d;
        d.SetParts([Shapes.Cylinder(Vec3.Zero, 1, 1, Color.White, 72)]);
        built = true;
    }

    // コードを書き換えた時にメッシュを作り直す。
    public static void Invalidate()
    {
        built = false;
        Crowd.Invalidate();
    }

    public static void ResetRun()
    {
        Crowd.Reset();
        vis.Clear();
        SquashX = 1.0f;
        SquashY = 1.0f;
        squashVx = 0.0f;
        squashVy = 0.0f;
    }

    public static void Kick(float sx, float sy)
    {
        SquashX = sx;
        SquashY = sy;
    }

    public static void Update(float dt)
    {
        Time = Time + dt;
        // バネで 1 に戻す
        float k = 260.0f;
        float d = 16.0f;
        squashVx = squashVx + ((1.0f - SquashX) * k - squashVx * d) * dt;
        squashVy = squashVy + ((1.0f - SquashY) * k - squashVy * d) * dt;
        SquashX = SquashX + squashVx * dt;
        SquashY = SquashY + squashVy * dt;
        blinkIn = blinkIn - dt;
        if (blinkIn <= 0.0f)
        {
            blink = 0.12f;
            blinkIn = 2.0f + Math.Abs(Math.Sin(Time * 7.3f)) * 2.5f;
        }
        blink = Math.Max(0.0f, blink - dt);
        ZoomPunch = Math.Max(0.0f, ZoomPunch - dt * 0.6f);
        BootPop = BootPop + dt;
    }

    // 今の時刻の様子 (DrawStatic がホリゾントと太陽に使う)。
    static DayKey day = Day.At(Day.TitleTime);

    static Color C(Vec3 v) => new Color(v.X, v.Y, v.Z);

    // 今の時刻の紙の色。舞台と同じ紙でできた物 (塔、客席、観客) に掛ける。
    public static Color Paper() => C(day.Paper);

    public static void Configure(R3d r, DayKey d)
    {
        day = d;
        var paper = MeshBuilder.Rgb(Meshes.Paper) * d.Paper;
        r.Background = C(paper);
        // 光は手前の上から当て、影は奥へ落とす。向きと色は時刻で変わる。
        r.Light.Dir = d.LightDir;
        r.Light.Color = C(d.LightColor);
        r.Light.Intensity = d.LightIntensity;
        r.Sky.Top = C(d.SkyTop);
        r.Sky.Bottom = C(d.SkyBottom);
        r.Sky.Intensity = d.SkyIntensity;
        r.Shadow.Enabled = true;
        r.Shadow.Size = 2048;
        r.Shadow.Center = new Vec3(0.0f, 6.0f, 4.0f);
        r.Shadow.Extent = 14.0f;
        r.Ssao.Enabled = true;
        r.Ssao.Radius = 0.45f;
        r.Ssao.Strength = 0.9f;
        r.Bloom.Enabled = true;
        r.Bloom.Threshold = 3.0f;
        r.Bloom.Strength = 0.5f;
        r.Exposure = 0.45f;
        r.BlackEv = -7.0f;
        r.WhiteEv = 3.0f;
        r.Saturation = 1.2f;
        r.Contrast = 1.0f;
        r.Vignette = 0.22f;
        r.Fog = new Renderer3dFog { Color = C(paper), Density = 0.0025f };
        r.Outline = null;
        // 開発用: TTH_DEBUG=ao / bloom / hdr で中間の絵を見る。
        r.DebugView = Args.Value("debug");
    }

    public static void DrawStatic(R3d r, Sim? sOrNull)
    {
        r.Draw(cyclo, Mat4.Identity, new Draw3dOptions { Tint = Paper() });
        r.Draw(plinth, Mat4.Identity);
        // 塔は影を落とさない。低い光の時に、遊ぶ面を横切る長い影になるため。
        r.DrawNoShadow(wings, Mat4.Identity, new Draw3dOptions { Tint = Paper() });
        // 奥の壁の太陽 (青い時間は月)。光の輪を重ねてにじませる。影は落とさない。
        if (day.SunSize > 0.01f)
        {
            var face = Mat4.RotateX(1.5708f);
            float sz = day.SunSize;
            r.Draw(disc, Mat4.Translate(day.SunPos) * face * Mat4.Scale(new Vec3(sz, 0.02f, sz)),
                new Draw3dOptions { Tint = C(day.SunColor), Blend = Blends.Alpha });
            r.Draw(disc, Mat4.Translate(day.SunPos + new Vec3(0.0f, 0.0f, 0.05f)) * face * Mat4.Scale(new Vec3(sz * 1.6f, 0.02f, sz * 1.6f)),
                new Draw3dOptions { Tint = new Color(day.SunColor.X, day.SunColor.Y, day.SunColor.Z, 0.18f), Blend = Blends.Alpha });
        }
        float danger = 0.0f;
        if (sOrNull is { } s && s.State == FrogState.Growing)
            danger = MathUtil.Saturate((s.Boot / s.SafeBoot() - 0.8f) / 0.2f);
        if (Dim > 0.0f && KillerId == -1)
            danger = 0.6f + 0.4f * Math.Abs(Math.Sin(Time * 18.0f));
        var spikeTint = new Color(1.0f + 4.0f * danger, 1.0f + 0.3f * danger, 1.0f + 0.3f * danger);
        // 梁は影を落とさない (Blend を付けた draw は影の pass に入らない)。影が奥の壁を横切る帯になるため。
        r.Draw(spikes, Mat4.Identity, new Draw3dOptions { Tint = spikeTint, Blend = Blends.Alpha });
    }

    static SnailVis VisOf(int id)
    {
        var vOrNull = vis.GetOrNull(id);
        if (vOrNull == null)
        {
            var vNow = new SnailVis { };
            vOrNull = vNow;
            vis[id] = vNow;
        }
        var v = vOrNull ?? throw new Exception("no v");
        return v;
    }

    public static void DrawSnails(R3d r, Sim s, float dt, bool frozen)
    {
        var p = s.P;
        // 消えたかたつむりの見た目の状態を捨てる
        List<int> alive = [];
        foreach (var sn in s.Snails)
            alive.Add(sn.Id);
        List<int> drop = [];
        foreach (var id in vis.Pairs().Select(pair => pair.Key))
        {
            if (!alive.Contains(id))
                drop.Add(id);
        }
        foreach (var id in drop)
            vis.Remove(id);

        foreach (var sn in s.Snails)
        {
            var kind = p.Kinds[sn.Kind];
            var v = VisOf(sn.Id);
            if (!frozen)
            {
                if (sn.Moving)
                    v.Phase = v.Phase + kind.Speed * dt * 9.0f;
                v.Stop = v.Stop + ((sn.Moving ? 0.0f : 1.0f) - v.Stop) * Math.Min(1.0f, dt * 12.0f);
                v.Born = Math.Min(1.0f, v.Born + dt * 4.0f);
                float windup = 0.0f;
                if (sn.Kind == 3 && !sn.Moving)
                    windup = MathUtil.Saturate(1.0f - sn.Timer / kind.Stop);
                v.Glow = windup;
            }
            float wx = Wx(p, SnailX(sn));
            if (sn.Kind == 3 && !sn.Moving)
                wx = wx + Math.Sin(Time * 80.0f) * 0.03f * v.Glow;
            float wave = sn.Moving ? Math.Sin(v.Phase) : 0.0f;
            float sx = 1.0f + 0.06f * wave - 0.04f * v.Stop;
            float sy = 1.0f - 0.05f * wave - 0.08f * v.Stop;
            float pop = 0.6f + 0.4f * EaseOutBack(v.Born);
            float lz = Lane(sn);
            var model = Mat4.Translate(new Vec3(wx, 0.0f, lz)) * Mat4.RotateY(sn.Dir > 0 ? 0.0f : Math.PI)
                * Mat4.Scale(new Vec3(sx * pop, sy * pop, pop));
            var mesh = snails[sn.Kind];
            float stop = v.Stop;
            float phase = v.Phase;
            // TODO(tcs): the function takes the bone: bone => …, with bone.Name and bone.Pivot
            // TODO(tcs): a lambda is one expression: a loop, or data that is given back
            var bones = Bones.Pack(mesh.Data, (name, x, y, z) =>
            {
                if (name == "head")
                    return Bones.PivotRot(new Vec3(x, y, z), Mat4.RotateZ(0.08f * Math.Sin(phase * 0.5f) - 0.35f * stop)
                        * Mat4.Scale(new Vec3(1.0f, 1.0f - 0.35f * stop, 1.0f)));
                if (name == "tail")
                    return Bones.PivotRot(new Vec3(x, y, z), Mat4.RotateZ(0.06f * Math.Sin(phase + 1.2f)));
                if (name == "shell")
                    return Bones.PivotRot(new Vec3(x, y, z), Mat4.RotateZ(0.05f * Math.Sin(phase + 2.0f) + 0.08f * stop));
                return null;
            });
            var tint = new Color(1.0f + 3.0f * v.Glow, 1.0f + 0.4f * v.Glow, 1.0f + 0.4f * v.Glow);
            if (Dim > 0.0f)
            {
                if (sn.Id == KillerId)
                {
                    float beat = 1.0f + 2.5f * Math.Abs(Math.Sin(Time * 18.0f));
                    tint = new Color(beat, 0.55f, 0.5f);
                }
                else
                {
                    float d = 1.0f - 0.65f * Dim;
                    tint = new Color(d, d, d);
                }
            }
            r.Draw(mesh, model, new Draw3dOptions { Bones = bones, Tint = tint });
            // 突進中は後ろに残像を引く
            if (sn.Kind == 3 && sn.Moving)
            {
                for (int i = 1; i <= 3; i++)
                {
                    var ghost = Mat4.Translate(new Vec3(wx - sn.Dir * 0.32f * i, 0.0f, lz)) * Mat4.RotateY(sn.Dir > 0 ? 0.0f : Math.PI)
                        * Mat4.Scale(new Vec3(sx * pop, sy * pop, pop));
                    r.Draw(mesh, ghost, new Draw3dOptions { Bones = bones, Tint = new Color(1.0f, 0.4f, 0.4f, 0.28f / i), Blend = Blends.Alpha });
                }
            }

            // 越えた印
            if (s.State == FrogState.Air && s.Crossed.Contains(sn.Id))
                r.Draw(Ball, Mat4.Translate(new Vec3(wx, 1.15f, lz)) * Mat4.Scale(Vec3.Splat(0.09f)),
                    new Draw3dOptions { Tint = new Color(4.0f, 3.0f, 0.8f), Blend = Blends.Alpha });
            // 止まっている残り時間の点
            if (!sn.Moving && Sim.Stops(kind))
            {
                int pips = 6;
                int left = (int)Math.Ceiling(sn.Timer / kind.Stop * pips);
                for (int i = 0; i < pips; i++)
                {
                    float px = wx + (i - (pips - 1) * 0.5f) * 0.14f;
                    float rad = i < left ? 0.05f : 0.025f;
                    r.Draw(Ball, Mat4.Translate(new Vec3(px, 1.0f, lz)) * Mat4.Scale(Vec3.Splat(rad)),
                        new Draw3dOptions { Tint = Color.Hex(Models.Ink), Blend = Blends.Alpha });
                }
            }
        }
    }

    // カエルとブーツ。fall が true の間は、死んで落ちていく姿を (fx, fy, fz, rot) で描く。
    public static void DrawFrog(R3d r, Sim s, bool fall, Vec3 fallPos, float fallRot, float gray)
    {
        var p = s.P;
        float x = Wx(p, Lerp(prevFX, s.FX));
        float y = Lerp(prevFY, s.FY);
        float z = 0.0f;
        float rz = 0.0f;
        float ry = s.Facing > 0 ? 0.0f : Math.PI;
        float legs = 0.0f;
        if (fall)
        {
            x = fallPos.X;
            y = fallPos.Y;
            z = fallPos.Z;
            rz = fallRot;
        }
        else if (s.State == FrogState.Air)
        {
            rz = Math.Clamp(s.VY * 0.045f, -0.6f, 0.5f);
            legs = AirHold ? 1.6f : 1.0f;
        }
        else if (s.State == FrogState.Growing)
        {
            // トゲの手前まで伸ばしたら、小刻みに震える (見た目だけ)
            float danger = MathUtil.Saturate((s.Boot / s.SafeBoot() - 0.85f) / 0.15f);
            x = x + Math.Sin(Time * 95.0f) * 0.025f * danger;
            rz = Math.Sin(Time * 71.0f) * 0.05f * danger;
        }
        var model = Mat4.Translate(new Vec3(x, y, z)) * Mat4.RotateY(ry) * Mat4.RotateZ(rz)
            * Mat4.Scale(new Vec3(SquashX, SquashY, 1.0f / Math.Max(0.6f, (SquashX + SquashY) * 0.5f)));
        float bl = blink > 0.0f ? 0.15f : 1.0f;
        if (fall)
            bl = 0.15f;
        // 死んだ瞬間は目を見開いて固まる
        if (Shocked)
            bl = 1.5f;
        float legRot = legs;
        var frogMesh = FrogMesh ?? throw new Exception("no frog mesh");
        // TODO(tcs): the function takes the bone: bone => …, with bone.Name and bone.Pivot
        // TODO(tcs): a lambda is one expression: a loop, or data that is given back
        var bones = Bones.Pack(frogMesh.Data, (name, bx, by, bz) =>
        {
            if (name == "eye_l" || name == "eye_r")
                return Bones.PivotRot(new Vec3(bx, by, bz), Mat4.Scale(new Vec3(1.0f, bl, 1.0f)));
            if (name == "leg_l" || name == "leg_r")
                return Bones.PivotRot(new Vec3(bx, by, bz),
                    Mat4.RotateZ(0.9f * legRot) * Mat4.Translate(new Vec3(-0.08f * legRot, -0.05f * legRot, 0.0f)));
            return null;
        });
        var tint = new Color(1.0f - 0.55f * gray, 1.0f - 0.35f * gray, 1.0f - 0.55f * gray);
        if (AirHold && !fall)
        {
            float glow = 1.25f + 0.15f * Math.Sin(Time * 30.0f);
            tint = new Color(glow, glow, glow * 0.85f);
        }
        r.Draw(frogMesh, model, new Draw3dOptions { Bones = bones, Tint = tint });

        if (!fall && s.State == FrogState.Growing)
            DrawBoots(r, s, x, y, ry);
    }

    // 押し始めてからの秒 (ブーツが弾んで現れる)。
    public static float BootPop = 1.0f;

    // 大きすぎる革の長靴。筒は段階ごとに少し細くなる入れ子で、段階の境目に金のベルトが巻かれる。
    // 上端には折り返しがあり、カエルの後ろ足が収まる。
    static void DrawBoots(R3d r, Sim s, float x, float boot, float ry)
    {
        int level = s.LevelOf(boot);
        float pop = EaseOutBack(MathUtil.Saturate(BootPop / 0.14f));
        float face = ry == 0.0f ? 1.0f : -1.0f;
        var leather = Color.Hex(Models.Leather);
        for (int side = -1; side <= 1; side += 2)
        {
            // 奥の靴は少し後ろに置き、横から見ても 2 本に見えるようにする
            float z = side * 0.22f;
            float bx = x - (side < 0 ? 0.02f : 0.16f) * face;
            float fs = 2.0f * pop;
            r.Draw(BootMesh, Mat4.Translate(new Vec3(bx, 0.0f, z)) * Mat4.RotateY(ry) * Mat4.Scale(new Vec3(fs, fs, fs)));
            float y0 = 0.6f;
            float top = boot - 0.02f;
            for (int k = 0; k < s.P.Levels; k++)
            {
                float lo = Math.Max(y0, k == 0 ? y0 : s.LevelStart(k));
                float hi = k + 1 < s.P.Levels ? s.LevelStart(k + 1) : 99.0f;
                float t = Math.Min(hi, top);
                if (t <= lo)
                    break;
                float rad = (0.22f - 0.012f * k) * pop;
                r.Draw(cyl, Mat4.Translate(new Vec3(bx, (lo + t) * 0.5f, z)) * Mat4.Scale(new Vec3(rad, t - lo, rad)),
                    new Draw3dOptions { Tint = leather });
                if (k > 0)
                {
                    float glow = level == k + 1 ? 2.4f : 1.0f;
                    r.Draw(cyl, Mat4.Translate(new Vec3(bx, lo, z)) * Mat4.Scale(new Vec3(rad + 0.022f, 0.075f, rad + 0.022f)),
                        new Draw3dOptions { Tint = new Color(1.0f * glow, 0.78f * glow, 0.24f * glow) });
                }
            }
            // 折り返し
            if (top > y0)
            {
                float cr = 0.31f * pop;
                r.Draw(cyl, Mat4.Translate(new Vec3(bx, top - 0.02f, z)) * Mat4.Scale(new Vec3(cr, 0.2f, cr)),
                    new Draw3dOptions { Tint = Color.Hex(Models.LeatherLight) });
            }
        }
    }

    // 今離した時の軌跡と着地点。物ではないので影を落とさない (Blend を付けた draw は影の pass に入らない)。
    public static void DrawPath(R3d r, Sim s)
    {
        if (s.State != FrogState.Growing)
            return;
        var p = s.P;
        s.PredictPath(path, 240);
        int n = path.Count / 2;
        for (int i = 3; i < n - 1; i += 4)
        {
            r.Draw(Ball, Mat4.Translate(new Vec3(Wx(p, path[i * 2]), path[i * 2 + 1] + 0.35f, 0.0f)) * Mat4.Scale(Vec3.Splat(0.055f)),
                new Draw3dOptions { Tint = Color.Hex(Models.Ink), Blend = Blends.Alpha });
        }
        if (n > 0)
        {
            float lx = Wx(p, path[(n - 1) * 2]);
            r.Draw(cyl, Mat4.Translate(new Vec3(lx, 0.01f, 0.0f)) * Mat4.Scale(new Vec3(0.32f, 0.02f, 0.32f)),
                new Draw3dOptions { Tint = Color.Hex(Models.Ink), Blend = Blends.Alpha });
            r.Draw(cyl, Mat4.Translate(new Vec3(lx, 0.03f, 0.0f)) * Mat4.Scale(new Vec3(0.22f, 0.02f, 0.22f)),
                new Draw3dOptions { Tint = new Color(2.2f, 1.6f, 0.4f), Blend = Blends.Alpha });
        }
    }

    public static float EaseOutBack(float t)
    {
        float c1 = 1.70158f;
        float c3 = c1 + 1.0f;
        float u = t - 1.0f;
        return 1.0f + c3 * u * u * u + c1 * u * u;
    }
}
