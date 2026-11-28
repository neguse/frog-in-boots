// lub の入口。入力を Sim に渡し、Sim の状態と出来事を絵文字の 2D で描く。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public readonly record struct Popup(string Text, float X, float Y, float Age, float Life, Color Tint, float Scale);

public enum Screen { Title = 0, Play = 1, Dying = 2, Over = 3 }

// 踏まれて潰れたかたつむりの残像。
public readonly record struct Ghost(float X, int Kind, int Dir, float Age);

public static class Game
{
    const int LW = 720;
    const int LH = 1280;
    const float Ppm = 80.0f;
    const float GroundY = 1060.0f;
    // 規則を変えたら上げる。記録はこの版の規則でだけ再生できる。
    const int RulesVersion = 2;

    static SpriteBatch? batch;
    static Text? font;
    static Atlas? frogTex;
    static Atlas? snailTex;
    static Atlas? bootTex;
    static Atlas? boomTex;
    static Atlas? starTex;
    static Atlas? whiteTex;
    static FixedStep? step;

    static SimParams prm = new SimParams();
    static Sim? sim;
    static Screen screen = Screen.Title;
    static float screenTime;
    static int best;
    static int seedCounter = 1;
    static int runSeed;
    static bool lastHeld;
    static List<int> toggles = new List<int>();
    static List<Popup> popups = new List<Popup>();
    static List<Ghost> ghosts = new List<Ghost>();
    static List<float> path = new List<float>();
    static List<int> warnWalls = new List<int>();
    static List<int> warnKinds = new List<int>();

    // 環境変数で自動で遊ぶ: TTH_BOT=<ボットの名前> か TTH_REPLAY=<seed>;<押した/離した tick の列>。
    static string? botName;
    static IBot? bot;
    static int replaySeed;
    static List<int>? replayToggles;
    static int replayAt;
    static bool replayHeld;

    // 死んでからの演出
    static float shock;
    static float fallX;
    static float fallY;
    static float fallVy;
    static float fallRot;
    static float boomX;
    static float boomY;

    public static void OnInit()
    {
        botName = Environment.GetEnvironmentVariable("TTH_BOT");
        var replay = Environment.GetEnvironmentVariable("TTH_REPLAY");
        if (replay != null && replay != "")
        {
            var parts = replay.Split(';');
            replaySeed = int.Parse(parts[0]);
            replayToggles = new List<int>();
            if (parts.Length > 1 && parts[1] != "")
            {
                foreach (var t in parts[1].Split(','))
                    replayToggles.Add(int.Parse(t));
            }
        }
        if (Sys.IsWeb())
            App.Config(new ConfigOpts { Width = LW, Height = LH });
        else
            App.Config(new ConfigOpts { Width = 540, Height = 960 });
    }

    public static void OnExport()
    {
        LoadResources();
    }

    static bool LoadResources()
    {
        batch ??= new SpriteBatch("tth/batch", LW, LH);
        frogTex ??= Atlas.FromPng("tth/frog", "data/emoji/1f438.png");
        snailTex ??= Atlas.FromPng("tth/snail", "data/emoji/1f40c.png");
        bootTex ??= Atlas.FromPng("tth/boot", "data/emoji/1f462.png");
        boomTex ??= Atlas.FromPng("tth/boom", "data/emoji/1f4a5.png");
        starTex ??= Atlas.FromPng("tth/star", "data/emoji/2b50.png");
        if (whiteTex == null)
        {
            var px = new List<int>();
            for (int i = 0; i < 4 * 4 * 4; i++)
                px.Add(255);
            whiteTex = Atlas.FromPixels("tth/white", 4, 4, px, 1);
        }
        bool ok = batch.Ensure();
        ok = frogTex.Ensure() && ok;
        ok = snailTex.Ensure() && ok;
        ok = bootTex.Ensure() && ok;
        ok = boomTex.Ensure() && ok;
        ok = starTex.Ensure() && ok;
        ok = whiteTex.Ensure() && ok;
        Io.LoadBytes("data/fonts/MPLUS1p-subset.ttf", out var ttf, out _, out _, out _);
        if (ttf == null)
            return false;
        font ??= new Text("tth/font", "data/fonts/MPLUS1p-subset.ttf", 64);
        font.Ensure();
        return ok;
    }

    public static void OnFrame(float dt)
    {
        if (!LoadResources())
            return;
        step ??= new FixedStep();
        step.Frame(dt, tickDt => Tick());
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            var g = ghosts[i];
            if (g.Age + dt > 0.45f)
                ghosts.RemoveAt(i);
            else
                ghosts[i] = g with { Age = g.Age + dt };
        }
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var p = popups[i];
            if (p.Age + dt > p.Life)
                popups.RemoveAt(i);
            else
                popups[i] = p with { Age = p.Age + dt, Y = p.Y - 60.0f * dt };
        }
        Draw();
    }

    static bool Held()
    {
        var s = step!;
        return Input.MouseDown() || Input.KeyDown("space") || s.MousePressed() || s.KeyPressed("space");
    }

    static bool Tapped()
    {
        if (Auto())
            return true;
        var s = step!;
        return s.MousePressed() || s.KeyPressed("space");
    }

    static bool Auto() => (botName != null && botName != "") || replayToggles != null;

    static bool AutoHeld(Sim s)
    {
        if (bot != null)
            return bot.Decide(s);
        var r = replayToggles!;
        while (replayAt < r.Count && r[replayAt] == s.Tick + 1)
        {
            replayHeld = !replayHeld;
            replayAt = replayAt + 1;
        }
        return replayHeld;
    }

    static void Tick()
    {
        screenTime = screenTime + Sim.Dt;
        if (screen == Screen.Title)
        {
            if (Tapped())
                StartRun();
            return;
        }
        if (screen == Screen.Over)
        {
            if (screenTime > 0.6f && Tapped())
                StartRun();
            return;
        }
        if (screen == Screen.Dying)
        {
            StepDying();
            return;
        }
        var s = sim!;
        bool held = Auto() ? AutoHeld(s) : Held();
        if (held != lastHeld)
        {
            toggles.Add(s.Tick + 1);
            lastHeld = held;
        }
        s.Step(held);
        foreach (var e in s.Events)
            OnSimEvent(s, e);
    }

    static void StartRun()
    {
        runSeed = seedCounter * 7919 + (int)(Sys.Seconds() * 1000.0f);
        seedCounter = seedCounter + 1;
        if (replayToggles != null)
        {
            runSeed = replaySeed;
            replayAt = 0;
            replayHeld = false;
        }
        if (botName != null && botName != "")
            bot = Bots.Make(botName, runSeed * 31 + 7);
        sim = new Sim(runSeed, prm);
        screen = Screen.Play;
        screenTime = 0.0f;
        // 開始の tap は押しっぱなしとして持ち越さない。
        lastHeld = false;
        toggles.Clear();
        popups.Clear();
        ghosts.Clear();
        warnWalls.Clear();
        warnKinds.Clear();
        foreach (var e in sim.Events)
            OnSimEvent(sim, e);
    }

    static float Sx(float x) => x * Ppm;
    static float Sy(float y) => GroundY - y * Ppm;

    static void OnSimEvent(Sim s, SimEvent e)
    {
        if (e.Kind == SimEventKind.Stomp)
        {
            ghosts.Add(new Ghost(e.X, e.B, s.VX > 0.0f ? -1 : 1, 0.0f));
            AddPopup($"STOMP x{s.Crossed.Count}", Sx(e.X), Sy(prm.SnailH) - 40.0f, 0.8f, Color.Hex(0xffe14d), 0.6f);
        }
        else if (e.Kind == SimEventKind.Cross)
        {
            AddPopup("+1", Sx(e.X), Sy(prm.SnailH) - 30.0f, 0.7f, Color.Hex(0xffffff), 0.6f);
        }
        else if (e.Kind == SimEventKind.Land)
        {
            if (e.A > 0)
            {
                string t = $"+{(int)e.X}";
                AddPopup(t, Sx(s.FX), Sy(1.6f), 1.2f, Color.Hex(0xffe14d), 0.9f + 0.1f * e.A);
                AddPopup($"{e.A} x L{e.B}", Sx(s.FX), Sy(1.0f), 1.0f, Color.Hex(0xffffff), 0.5f);
            }
        }
        else if (e.Kind == SimEventKind.Warn)
        {
            warnWalls.Add(e.A);
            warnKinds.Add(e.B);
        }
        else if (e.Kind == SimEventKind.Spawn)
        {
            for (int i = 0; i < warnWalls.Count; i++)
            {
                if (warnWalls[i] == e.A && warnKinds[i] == e.B)
                {
                    warnWalls.RemoveAt(i);
                    warnKinds.RemoveAt(i);
                    break;
                }
            }
        }
        else if (e.Kind == SimEventKind.Death)
        {
            BeginDying(s, e);
        }
    }

    static void AddPopup(string text, float x, float y, float life, Color tint, float scale)
    {
        popups.Add(new Popup(text, x, y, 0.0f, life, tint, scale));
    }

    static void BeginDying(Sim s, SimEvent e)
    {
        screen = Screen.Dying;
        screenTime = 0.0f;
        shock = 0.35f;
        fallX = s.FX;
        fallY = s.FY;
        fallVy = 9.0f;
        fallRot = 0.0f;
        boomX = s.FX;
        boomY = s.FY + prm.FrogR;
        if (e.A == (int)DeathCause.Spikes)
        {
            boomY = prm.Ceiling;
            fallVy = 0.0f;
        }
        foreach (var sn in s.Snails)
        {
            if (sn.Id == e.B)
            {
                boomX = (s.FX + sn.X) * 0.5f;
                boomY = e.A == (int)DeathCause.Boots ? Math.Min(s.FY, prm.SnailH * 0.5f) : (s.FY + prm.FrogR + prm.SnailH * 0.5f) * 0.5f;
            }
        }
        if (s.Score > best)
            best = s.Score;
        SaveRun(s);
    }

    static void StepDying()
    {
        if (shock > 0.0f)
        {
            shock = shock - Sim.Dt;
            return;
        }
        fallVy = fallVy - 30.0f * Sim.Dt;
        fallY = fallY + fallVy * Sim.Dt;
        fallRot = fallRot + 9.0f * Sim.Dt;
        if (Sy(fallY) > LH + 200.0f)
        {
            screen = Screen.Over;
            screenTime = 0.0f;
        }
    }

    // 人のプレイを記録し、ボットの腕前を合わせるのに使う。
    static void SaveRun(Sim s)
    {
        if (Sys.IsWeb())
            return;
        Io.LoadText("save/tth/runs.txt", out var text, out _, out var status, out _);
        if (status == Io.Status.Pending)
            return;
        string line = $"rules={RulesVersion} seed={runSeed} ticks={s.Tick} score={s.Score} cause={(int)s.Cause} toggles={string.Join(",", toggles)}\n";
        Io.SaveText("save/tth/runs.txt", (text ?? "") + line);
    }

    static Color KindColor(int kind)
    {
        if (kind == 1)
            return Color.Rgb(1.0f, 0.88f, 0.2f);
        if (kind == 2)
            return Color.Rgb(0.35f, 0.6f, 1.0f);
        if (kind == 3)
            return Color.Rgb(1.0f, 0.3f, 0.3f);
        if (kind == 4)
            return Color.Rgb(0.72f, 0.4f, 1.0f);
        return Color.Rgb(0.55f, 1.0f, 0.5f);
    }

    static void Draw()
    {
        var b = batch!;
        Gfx.BeginPass(new PassOpts
        {
            Target = Gfx.MainTex,
            ClearColor = new float[] { 0.86f, 0.92f, 0.84f, 1.0f },
        });

        b.Begin();
        b.Rect(0, GroundY, LW, LH - GroundY, Color.Hex(0x5d7f3a));
        b.Rect(0, GroundY, LW, 10, Color.Hex(0x7ea84c));
        b.Rect(0, 0, 8, GroundY, Color.Hex(0x9fb39a));
        b.Rect(LW - 8, 0, 8, GroundY, Color.Hex(0x9fb39a));
        if (sim != null)
        {
            for (int k = 1; k < prm.Levels; k++)
            {
                float y = Sy(sim.LevelStart(k));
                b.Rect(0, y, 18, 3, Color.Hex(0xb9c7b4));
            }
        }
        b.Flush();
        DrawSpikes(b);

        if (sim != null)
            DrawWorld(sim, b);

        b.Begin();
        DrawPopups(b);
        DrawHud(b);
        b.Flush();

        if (shock > 0.0f && screen == Screen.Dying)
        {
            b.Begin();
            b.Rect(0, 0, LW, LH, Color.Rgb(1.0f, 1.0f, 1.0f, Math.Clamp(shock / 0.35f, 0.0f, 1.0f) * 0.6f));
            b.Flush();
        }

        Gfx.EndPass();
    }

    // 天井のトゲ。先が Ceiling の高さに並ぶ。
    static void DrawSpikes(SpriteBatch b)
    {
        float tip = Sy(prm.Ceiling);
        float half = 20.0f;
        var ink = Color.Hex(0x3b4a38);
        b.Begin();
        b.Rect(0, tip - half - 26.0f, LW, 26.0f, ink);
        for (float x = 18.0f; x < LW; x += 36.0f)
            b.Sprite(whiteTex!, new Rect(0, 0, 4, 4), x, tip - half, half * 1.414f, half * 1.414f, 0.785398f, ink);
        b.Flush();
    }

    // かたつむりを描く中心と大きさ。止まっていると潰れ、突進する色は身構えて震える。
    static void SnailPose(Sim s, Snail sn, out float sx, out float cy, out float w, out float h)
    {
        var kind = prm.Kinds[sn.Kind];
        float t = s.Time;
        w = 80.0f;
        h = 80.0f;
        float bob = 0.0f;
        if (sn.Moving)
            bob = (float)Math.Abs(Math.Sin(t * 10.0f + sn.Id)) * 4.0f;
        else
        {
            w = 86.0f;
            h = 68.0f;
        }
        cy = GroundY - h * 0.5f + 4.0f - bob;
        sx = Sx(sn.X);
        if (!sn.Moving && sn.Kind == 3)
            sx = sx + (float)Math.Sin(t * 70.0f) * 3.0f * (1.0f - sn.Timer / kind.Stop);
    }

    static void DrawWorld(Sim s, SpriteBatch b)
    {
        float t = s.Time;

        // かたつむりの絵と、踏まれた残像
        b.Begin();
        foreach (var sn in s.Snails)
        {
            SnailPose(s, sn, out float sx, out float cy, out float w, out float h);
            b.Sprite(snailTex!, new Rect(0, 0, 72, 72), sx, cy, sn.Dir > 0 ? -w : w, h, 0.0f);
        }
        foreach (var g in ghosts)
        {
            float k = g.Age / 0.45f;
            float gw = 90.0f + 30.0f * k;
            float gh = 26.0f * (1.0f - k) + 4.0f;
            float a = 1.0f - k;
            b.Sprite(snailTex!, new Rect(0, 0, 72, 72), Sx(g.X), GroundY - gh * 0.5f, g.Dir > 0 ? -gw : gw, gh, 0.0f, Color.Rgb(1.0f, 1.0f, 1.0f, a));
            var c = KindColor(g.Kind);
            b.Disc(Sx(g.X), GroundY - gh * 0.5f, 18.0f + 40.0f * k, Color.Rgb(c.R, c.G, c.B, a * 0.6f));
        }
        b.Flush();

        // 殻の色、トゲ、止まっている残り時間、予告。絵の上に重ねるので層を分ける。
        b.Begin();
        foreach (var sn in s.Snails)
        {
            var kind = prm.Kinds[sn.Kind];
            if (!kind.Thorny)
                continue;
            SnailPose(s, sn, out float sx, out float cy, out float w, out float h);
            float shellX = sx + (sn.Dir > 0 ? -w : w) * 0.14f;
            for (int k = 0; k < 5; k++)
            {
                float a = 3.14159f * (0.1f + 0.2f * k);
                float r = w * 0.3f;
                float tx = shellX - (float)Math.Cos(a) * r;
                float ty = cy + h * 0.05f - (float)Math.Sin(a) * r;
                b.Sprite(whiteTex!, new Rect(0, 0, 4, 4), tx, ty, 14.0f, 14.0f, 0.785398f + a, Color.Hex(0x2b3a28));
            }
        }
        foreach (var sn in s.Snails)
        {
            var kind = prm.Kinds[sn.Kind];
            SnailPose(s, sn, out float sx, out float cy, out float w, out float h);
            var c = KindColor(sn.Kind);
            if (!sn.Moving)
                c = Color.Rgb(c.R * 0.75f, c.G * 0.75f, c.B * 0.75f);
            float shellX = sx + (sn.Dir > 0 ? -w : w) * 0.14f;
            b.Disc(shellX, cy + h * 0.05f, w * 0.27f, Color.Hex(0x2b3a28));
            b.Disc(shellX, cy + h * 0.05f, w * 0.23f, c);
            if (s.State == FrogState.Air && s.Crossed.Contains(sn.Id))
                b.Disc(Sx(sn.X), Sy(prm.SnailH) - 40.0f, 10.0f, Color.Hex(0xffffff));
            // 止まっている間は、残り時間を点の数で見せる。
            if (!sn.Moving && Sim.Stops(kind))
            {
                int pips = 6;
                int left = (int)Math.Ceiling(sn.Timer / kind.Stop * pips);
                for (int k = 0; k < pips; k++)
                {
                    float px = sx + (k - (pips - 1) * 0.5f) * 13.0f;
                    float py = GroundY - 92.0f;
                    if (k < left)
                        b.Disc(px, py, 6.0f, Color.Hex(0x2b3a28));
                    else
                        b.Disc(px, py, 3.0f, Color.Hex(0x2b3a28, 0.35f));
                }
            }
        }
        for (int i = 0; i < warnWalls.Count; i++)
        {
            float blink = (float)Math.Sin(t * 18.0f) > 0.0f ? 1.0f : 0.35f;
            var c = KindColor(warnKinds[i]);
            float x = warnWalls[i] < 0 ? 26.0f : LW - 26.0f;
            b.Disc(x, GroundY - 30.0f, 22.0f, Color.Rgb(c.R, c.G, c.B, blink));
        }
        b.Flush();

        // ブーツ
        if (s.State == FrogState.Growing)
        {
            b.Begin();
            float top = Sy(s.Boot);
            float bw = prm.BootHalfW * Ppm;
            b.Rect(Sx(s.FX) - bw, top, bw * 2.0f, GroundY - top, Color.Hex(0x8a2f2a));
            for (int k = 1; k < prm.Levels; k++)
            {
                float lv = s.LevelStart(k);
                if (lv > s.Boot)
                    break;
                b.Rect(Sx(s.FX) - bw - 4.0f, Sy(lv) - 3.0f, bw * 2.0f + 8.0f, 6.0f, Color.Hex(0xf2d16b));
            }
            b.Flush();
            b.Begin();
            float bootS = 64.0f;
            float bootW = s.Facing > 0 ? -bootS : bootS;
            b.Sprite(bootTex!, new Rect(0, 0, 72, 72), Sx(s.FX), GroundY - bootS * 0.5f, bootW, bootS, 0.0f);
            b.Flush();

            // 今離したときの軌跡
            b.Begin();
            s.PredictPath(path, 200);
            for (int i = 0; i + 1 < path.Count; i += 2)
            {
                if ((i / 2) % 4 != 0 && i + 2 < path.Count)
                    continue;
                bool last = i + 2 >= path.Count;
                float px = Sx(path[i]);
                float py = Sy(path[i + 1] + prm.FrogR);
                if (last)
                {
                    b.Disc(px, GroundY - 4.0f, 16.0f, Color.Hex(0x2b3a28, 0.85f));
                    b.Disc(px, GroundY - 4.0f, 9.0f, Color.Hex(0xffe14d));
                }
                else
                {
                    b.Disc(px, py, 6.0f, Color.Hex(0x2b3a28, 0.8f));
                }
            }
            b.Flush();
        }

        // カエル
        b.Begin();
        float fy = s.FY;
        float fx = s.FX;
        float rot = 0.0f;
        if (screen == Screen.Dying || screen == Screen.Over)
        {
            fx = fallX;
            fy = fallY;
            rot = fallRot;
        }
        else if (s.State == FrogState.Air)
        {
            rot = -s.VX * 0.04f;
        }
        float fs = 76.0f;
        if (s.State == FrogState.Growing)
            fs = 72.0f + 4.0f * (float)Math.Sin(t * 30.0f);
        b.Sprite(frogTex!, new Rect(0, 0, 72, 72), Sx(fx), Sy(fy + 0.47f), fs, fs, rot);
        if (screen == Screen.Play)
        {
            // 前の向きの印
            float ax = Sx(fx) + s.Facing * 46.0f;
            b.Disc(ax, Sy(fy + 0.47f), 7.0f, Color.Hex(0x2b4a22));
            b.Disc(ax + s.Facing * 14.0f, Sy(fy + 0.47f), 4.0f, Color.Hex(0x2b4a22));
        }
        if (screen == Screen.Dying && shock > 0.0f)
        {
            float bs = 150.0f * (1.0f + (0.35f - shock) * 1.5f);
            b.Sprite(boomTex!, new Rect(0, 0, 72, 72), Sx(boomX), Sy(boomY), bs, bs, 0.0f);
        }
        b.Flush();

        if (screen == Screen.Play && s.State == FrogState.Air && s.Crossed.Count > 0)
        {
            b.Begin();
            DrawCentered(b, $"x{s.Crossed.Count}", Sx(s.FX), Sy(s.FY + 1.3f), 0.7f, Color.Hex(0xffffff));
            b.Flush();
        }
        if (screen == Screen.Play && s.State == FrogState.Growing)
        {
            b.Begin();
            int lv = s.LevelOf(s.Boot);
            DrawCentered(b, $"L{lv}", Sx(s.FX) - s.Facing * 70.0f, Sy(s.FY + 0.3f), 0.6f, Color.Hex(0xf2d16b));
            b.Flush();
        }
    }

    static void DrawCentered(SpriteBatch b, string text, float cx, float baseline, float scale, Color tint)
    {
        var f = font!;
        float w = f.Width(text, scale);
        f.Draw(b, text, cx - w * 0.5f + 3.0f, baseline + 3.0f, Color.Rgb(0.0f, 0.0f, 0.0f, tint.A * 0.45f), scale);
        f.Draw(b, text, cx - w * 0.5f, baseline, tint, scale);
    }

    static void DrawPopups(SpriteBatch b)
    {
        foreach (var p in popups)
        {
            float a = 1.0f - p.Age / p.Life;
            DrawCentered(b, p.Text, p.X, p.Y, p.Scale, Color.Rgb(p.Tint.R, p.Tint.G, p.Tint.B, a));
        }
    }

    static void DrawHud(SpriteBatch b)
    {
        var white = Color.Hex(0xffffff);
        var ink = Color.Hex(0x2b3a28);
        if (screen == Screen.Title)
        {
            DrawCentered(b, "TAP TO HOP", LW * 0.5f, 360.0f, 1.4f, ink);
            DrawCentered(b, "with growing boots", LW * 0.5f, 430.0f, 0.6f, ink);
            DrawCentered(b, "hold: grow boots", LW * 0.5f, 600.0f, 0.55f, ink);
            DrawCentered(b, "release: hop forward", LW * 0.5f, 650.0f, 0.55f, ink);
            DrawCentered(b, "don't touch the snails", LW * 0.5f, 700.0f, 0.55f, ink);
            float blink = (float)Math.Sin(screenTime * 5.0f) * 0.5f + 0.5f;
            DrawCentered(b, "TAP TO START", LW * 0.5f, 880.0f, 0.8f, Color.Rgb(ink.R, ink.G, ink.B, 0.4f + 0.6f * blink));
            if (best > 0)
                DrawCentered(b, $"BEST {best}", LW * 0.5f, 1180.0f, 0.6f, white);
            return;
        }
        var s = sim!;
        DrawCentered(b, $"{s.Score}", LW * 0.5f, 110.0f, 1.2f, ink);
        DrawCentered(b, $"BEST {Math.Max(best, s.Score)}", LW * 0.5f, 165.0f, 0.42f, ink);
        if (screen == Screen.Over)
        {
            DrawCentered(b, "GAME OVER", LW * 0.5f, 520.0f, 1.2f, ink);
            DrawCentered(b, $"{s.Score}", LW * 0.5f, 640.0f, 1.0f, ink);
            if (s.Score >= best && s.Score > 0)
                DrawCentered(b, "NEW BEST!", LW * 0.5f, 710.0f, 0.6f, Color.Hex(0xd0702a));
            if (screenTime > 0.6f)
                DrawCentered(b, "TAP TO RETRY", LW * 0.5f, 860.0f, 0.7f, ink);
        }
    }
}
