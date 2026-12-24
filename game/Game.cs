// lub の入口。入力を Sim に渡し、Sim の出来事を演出 (Stage / Fx / Hud) に渡す。

using Lub;
using Lubx;

enum Screen { Title , Play , Dying , Over  }

class Game : IGame
{
    // 規則を変えたら上げる。記録はこの版の規則でだけ再生できる。
    const int RulesVersion = 5;
    const float ShockSec = 1.0f;

    FixedStep? step = null;
    SimParams prm = new SimParams { };
    Sim? sim = null;
    Screen screen = Screen.Title;
    float screenTime = 0;
    float titleK = 1.0f;
    int best = 0;
    bool muted = false;
    // 最高点の保存先 (Web は IndexedDB)。読み終わるまでは保存しない。
    const string BestPath = "save/frog-in-boots/best.txt";
    bool bestLoaded = false;
    int seedCounter = 1;
    int runSeed = 0;
    bool lastHeld = false;
    List<int> toggles = [];
    // 時間を止める残り秒 (踏んだ瞬間と、死んだ瞬間)
    float freeze = 0;

    // 死んで落ちていくカエル
    float shock = 0;
    Vec3 fallPos = new Vec3(0, 0, 0);
    Vec3 fallVel = new Vec3(0, 0, 0);
    float fallRot = 0;
    Vec3 hitAt = new Vec3(0, 0, 0);
    // 後処理の脈 (色ずれと閃光)。出来事で立ち上がり、すぐ消える。
    float chromaPulse = 0;
    float flashPulse = 0;
    // 1 回のジャンプの中で続けて踏んだ数と、続けて踏んだ後の一瞬のスローの残り秒
    int stompChain = 0;
    float slowmo = 0;
    List<Color> Confetti = [
        new Color(1.6f, 1.25f, 0.4f), Color.Hex(0x4F7CFF), Color.Hex(0xFF8A1F), Color.Hex(0xE94FB0), Color.Hex(0x47C266), new Color(1.4f, 1.4f, 1.4f),
    ];

    // 環境変数で自動で遊ぶ: TTH_BOT=<ボットの名前> か TTH_REPLAY=<seed>;<押した/離した tick の列>。
    string? botName = null;
    IBot? bot = null;
    int replaySeed = 0;
    List<int>? replayToggles = null;
    int replayAt = 0;
    bool replayHeld = false;
    int skipTo = 0;
    // 開発用: TTH_FPS=1 か、確認用の版 (data/qa.txt を入れて出した Web 版) で、左上に FPS を出す。
    const string QaPath = "data/qa.txt";
    bool showFps = false;
    bool qaRead = false;

    public void Init()
    {
        botName = Args.Value("bot");
        if (Args.Value("skip") is { } skip && skip != "")
            skipTo = skip.ToIntOrNull() ?? 0;
        showFps = Args.Value("fps") != null;
        if (Args.Value("replay") is { } replay && replay != "")
        {
            // TODO(tcs): 'x' is a number now: compare it with s.ByteAt(at) or s.CodeAt(at), or write "x"
            var parts = replay.Split(';');
            replaySeed = parts[0].ToIntOrNull() ?? 0;
            List<int> rt = [];
            replayToggles = rt;
            if (parts.Length > 1 && parts[1] != "")
            {
                // TODO(tcs): this is no TinyC#: foreach over 
                // TODO(tcs): 'x' is a number now: compare it with s.ByteAt(at) or s.CodeAt(at), or write "x"
                foreach (var t in parts[1].Split(','))
                    rt.Add(t.ToIntOrNull() ?? 0);
            }
        }
        // 窓の大きさ。TTH_SIZE=720x1280 があればそれに従う。Web 版では page が、枠の縦横比に合わせた大きさをこれで渡す。
        if (Args.Value("size") is { } size && size != "")
        {
            // TODO(tcs): 'x' is a number now: compare it with s.ByteAt(at) or s.CodeAt(at), or write "x"
            var wh = size.Split('x');
            App.Config(new ConfigOptions { Width = wh[0].ToIntOrNull() ?? 0, Height = wh[1].ToIntOrNull() ?? 0 });
        }
        else if (Sys.IsWeb())
            App.Config(new ConfigOptions { Width = Hud.ColW, Height = Hud.ColH });
        else
            App.Config(new ConfigOptions { Width = 540, Height = 960 });
    }

    // TODO(tcs): this runs at the start of the first frame now, and of the first one after a reload
    void OnReload()
    {
        Stage.Invalidate();
    }

    void OnExport()
    {
        // 確認用の版を出す時だけ data/qa.txt があり、page に入る
        _ = Io.LoadText(QaPath);
        _ = Hud.Load();
        Stage.Build();
        var r = Stage.R ?? throw new Exception("no r");
        Stage.Configure(r, Day.At(Day.TitleTime));
        r.Begin(Cam.Make(0.0f, 0.0f));
        r.End();
        Hud.Begin();
        Hud.DrawText("0", 0, 0, 100, Color.Hex(0xffffff), true);
        Hud.End();
    }

    public void Frame(float dt)
    {
        if (App.JustLoaded()) OnReload();
        if (App.Exporting())
        {
            OnExport();
            return;
        }
        if (!Hud.Load())
            return;
        Stage.Build();
        var simNow = sim ?? Sim.Make(1, prm);
        sim = simNow;
        var stepNow = step ?? new FixedStep { };
        step = stepNow;
        LoadBest();
        if (!qaRead)
        {
            qaRead = true;
            var qa = Io.LoadText(QaPath).Text;
            if (qa != null)
                showFps = true;
        }
        // 続けて踏んだ直後は、一瞬だけ時間をゆっくり進める
        float timeScale = 1.0f;
        if (slowmo > 0.0f)
        {
            slowmo = slowmo - dt;
            timeScale = 0.45f;
        }
        // 開発用: TTH_SKIP=<tick> で、自動で遊ぶ回をその tick まで一気に進める (見せ場を録画する時)。
        if (skipTo > 0 && Auto() && simNow.Tick < skipTo)
        {
            for (int i = 0; i < 200 && (screen == Screen.Title || simNow.Tick < skipTo); i++)
                Tick();
            Fx.Clear();
            Hud.Clear();
        }
        else
            stepNow.Add(dt * timeScale);
            while (stepNow.Next()) Tick();

        Sound.Update(dt);
        PlayLoops();
        float vdt = freeze > 0.0f ? 0.0f : dt;
        Stage.Update(vdt);
        Crowd.Update(vdt);
        Fx.Update(vdt);
        Hud.Update(dt);
        float titleTarget = screen == Screen.Title ? 1.0f : 0.0f;
        titleK = titleK + (titleTarget - titleK) * Math.Min(1.0f, dt * 4.0f);
        if (screen == Screen.Dying)
            UpdateDying(dt);
        float deathTarget = screen == Screen.Dying && shock > 0.0f ? 1.0f : 0.0f;
        Cam.DeathK = Cam.DeathK + (deathTarget - Cam.DeathK) * Math.Min(1.0f, dt * (deathTarget > 0.0f ? 10.0f : 3.0f));
        float overTarget = screen == Screen.Over ? 1.0f : 0.0f;
        Cam.OverK = Cam.OverK + (overTarget - Cam.OverK) * Math.Min(1.0f, dt * (overTarget > 0.0f ? 1.5f : 4.0f));
        // TODO(tcs): Tick() may have put another sim in place
        Cam.Update(dt, Stage.Wx(simNow.P, simNow.FX), simNow.FY + simNow.P.HeadH);
        // TODO(tcs): Tick() may have put another sim in place
        Stage.AirHold = screen == Screen.Play && simNow.State == FrogState.Air && lastHeld;
        Stage.Dim = screen == Screen.Dying && shock > 0.0f ? Math.Min(1.0f, Stage.Dim + dt * 8.0f) : Math.Max(0.0f, Stage.Dim - dt * 3.0f);
        Stage.Shocked = screen == Screen.Dying && shock > 0.0f;
        UpdateIdle(dt);
        if (screen == Screen.Title)
            UpdateTitle(dt);
        if (screen == Screen.Play && freeze <= 0.0f)
            Trail(dt);
        Draw(dt);
    }

    // 遊んでいる間、地上で押さずにいる秒。押さない人にだけ「押せば跳べる」と合図する。
    float idleTime = 0;
    // その回で 1 回でも跳んだら、もう合図を出さない。
    bool hopped = false;

    void UpdateIdle(float dt)
    {
        var s = sim ?? throw new Exception("no sim");
        if (screen != Screen.Play || s.State != FrogState.Ground || lastHeld)
        {
            idleTime = 0.0f;
            return;
        }
        idleTime = idleTime + dt;
    }

    void DrawIdleHint(Sim s, Mat4 vp)
    {
        if (screen != Screen.Play || hopped || idleTime < 2.0f)
            return;
        if (Hud.Project(vp, W(s, s.FX, s.FY + 0.5f)) is not { } at)
            return;
        float t = idleTime - 2.0f;
        float a = MathUtil.Saturate(t * 4.0f);
        // タップを表す、カエルから広がる輪
        for (int i = 0; i < 2; i++)
        {
            float k = (t * 1.2f + i * 0.5f) % 1.0f;
            Hud.Disc(at.X, at.Y, 30.0f + 90.0f * k, new Color(1.0f, 0.78f, 0.24f, 0.35f * (1.0f - k) * a));
        }
        Hud.Layer();
        float bounce = 1.0f + 0.08f * Math.Abs(Math.Sin(t * 6.0f));
        float x = Math.Clamp(at.X, 170.0f, Hud.LW - 170.0f);
        Logo.Pop(Hud.Batch(), "TAP TO HOP!", x, at.Y - 110.0f, 64.0f * bounce, 1.0f, 1.0f, new Color(1.0f, 0.78f, 0.24f, a), new Color(0.07f, 0.07f, 0.09f, a));
        Hud.Layer();
    }

    // L4 以上で跳んだ間は、カエルの後ろに金の粉を残す。
    float trailIn = 0;

    void Trail(float dt)
    {
        var s = sim ?? throw new Exception("no sim");
        if (s.State != FrogState.Air || s.LaunchLevel < 4)
            return;
        trailIn = trailIn - dt;
        if (trailIn > 0.0f)
            return;
        trailIn = 0.04f;
        Fx.Burst(W(s, s.FX, s.FY + 0.35f), Gold(1.8f), 1, 0.6f, 0.09f, 0.0f);
    }

    // 題名の間、カエルはときどき小さく跳ねる。
    float titleTime = 0;

    void UpdateTitle(float dt)
    {
        var s = sim ?? throw new Exception("no sim");
        float before = titleTime % 2.6f;
        titleTime = titleTime + dt;
        float p = titleTime % 2.6f;
        if (p < before)
            Stage.Kick(0.85f, 1.2f);
        float hop = 0.45f;
        if (p < hop)
        {
            s.State = FrogState.Air;
            s.FY = 0.8f * Math.Sin(Math.PI * p / hop);
            s.VY = 3.0f - 12.0f * p / hop;
        }
        else
        {
            if (s.State == FrogState.Air)
                Stage.Kick(1.25f, 0.75f);
            s.State = FrogState.Ground;
            s.FY = 0.0f;
        }
        Stage.Snapshot(s);
    }

    // 背景の和音と、伸びるブーツの唸り。
    void PlayLoops()
    {
        if (Input.KeyPressed(Key.M))
            muted = !muted;
        Audio.MasterVolume(muted ? 0.0f : 0.7f);
        // 背景の和音は、死んでからもう一度始めるまで止める。
        if (screen == Screen.Title || screen == Screen.Play)
            Sound.Loop("pad", "pad", screen == Screen.Title ? 0.45f : 0.28f);
        if (screen == Screen.Play && sim is { } s && s.State == FrogState.Growing)
        {
            float k = MathUtil.Saturate(s.Boot / s.SafeBoot());
            Sound.Loop("hum", "hum", 0.22f + 0.25f * k, 0.8f + 1.4f * k);
        }
    }

    // 遊ぶボタン: マウス (タッチ) と、これらのキーのどれでも同じ 1 つのボタンとして扱う。
    static readonly List<string> buttonKeys = ["space", "enter", "up", "z", "x", "w"];

    bool Held()
    {
        var s = step ?? throw new Exception("no step");
        if (Input.MouseDown() || s.MousePressed())
            return true;
        foreach (var k in buttonKeys)
        {
            // TODO(tcs): a key is one of the enum Key now
            if (Input.KeyDown(k) || s.KeyPressed(k))
                return true;
        }
        return false;
    }

    bool Tapped()
    {
        if (Auto())
            return true;
        var s = step ?? throw new Exception("no step");
        if (s.MousePressed())
            return true;
        foreach (var k in buttonKeys)
        {
            // TODO(tcs): a key is one of the enum Key now
            if (s.KeyPressed(k))
                return true;
        }
        return false;
    }

    bool Auto() => (botName != null && botName != "") || replayToggles != null;

    bool AutoHeld(Sim s)
    {
        if (bot is { } b)
            return b.Decide(s);
        var r = replayToggles ?? throw new Exception("no replay toggles");
        while (replayAt < r.Count && r[replayAt] == s.Tick + 1)
        {
            replayHeld = !replayHeld;
            replayAt = replayAt + 1;
        }
        return replayHeld;
    }

    void Tick()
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
            if (screenTime > 0.4f && Tapped())
                StartRun();
            return;
        }
        if (screen == Screen.Dying)
            return;
        if (freeze > 0.0f)
        {
            freeze = freeze - Sim.Dt;
            return;
        }
        var s = sim ?? throw new Exception("no sim");
        bool held = Auto() ? AutoHeld(s) : Held();
        if (held != lastHeld)
        {
            toggles.Add(s.Tick + 1);
            lastHeld = held;
        }
        Stage.Snapshot(s);
        s.Step(held);
        foreach (var e in s.Events)
            OnSimEvent(s, e);
    }

    void StartRun()
    {
        runSeed = seedCounter * 7919 + (int)(Sys.Seconds() * 1000.0f);
        seedCounter = seedCounter + 1;
        if (replayToggles != null)
        {
            runSeed = replaySeed;
            replayAt = 0;
            replayHeld = false;
        }
        if (botName is { } bn && bn != "")
            bot = Bots.Make(bn, runSeed * 31 + 7);
        var simNow = Sim.Make(runSeed, prm);
        sim = simNow;
        screen = Screen.Play;
        screenTime = 0.0f;
        freeze = 0.0f;
        shock = 0.0f;
        // 開始の tap は押しっぱなしとして持ち越さない。
        lastHeld = false;
        toggles.Clear();
        stompChain = 0;
        slowmo = 0.0f;
        Sound.ClearLater();
        for (int i = 0; i < 4; i++)
            Sound.Later(i * 0.06f, "bell", 0.35f, Sound.Note(i * 2));
        Fx.Clear();
        Hud.Clear();
        Stage.ResetRun();
        Stage.Snapshot(simNow);
        Stage.KillerId = -2;
        idleTime = 0.0f;
        hopped = false;
    }

    static Vec3 W(Sim s, float x, float y) => new Vec3(Stage.Wx(s.P, x), y, 0.0f);

    // 画面の左右の位置で音を振る。
    static float Pan(Sim s, float x) => Math.Clamp((x / s.P.Width - 0.5f) * 1.2f, -0.8f, 0.8f);

    static Color Gold(float k) => new Color(1.0f * k, 0.78f * k, 0.24f * k);

    void OnSimEvent(Sim s, SimEvent e)
    {
        var p = s.P;
        if (e.Kind == SimEventKind.Launch)
        {
            stompChain = 0;
            hopped = true;
            Stage.Kick(0.78f, 1.32f);
            // ブーツは革と金の破片になって砕ける
            float h = Math.Max(0.4f, e.X);
            var leather = Color.Hex(Models.Leather);
            for (int side = -1; side <= 1; side += 2)
            {
                for (float y = 0.2f; y < h; y += 0.4f)
                    Fx.Burst(new Vec3(Stage.Wx(p, s.FX), y, side * 0.2f), leather, 2, 3.5f, 0.2f, 0.2f);
                for (int k = 1; k < p.Levels; k++)
                {
                    float ly = s.LevelStart(k);
                    if (ly < h)
                        Fx.Burst(new Vec3(Stage.Wx(p, s.FX), ly, side * 0.2f), Gold(1.6f), 2, 4.0f, 0.14f, 0.3f);
                }
            }
            Fx.Burst(W(s, s.FX, 0.15f), leather, 5, 3.0f, 0.24f, 0.5f);
            Sound.Play("shatter", 0.35f + 0.08f * e.A, 0.9f + 0.05f * e.A, Pan(s, s.FX));
            Sound.Play("pop", 0.5f, 0.8f + 0.12f * e.A, Pan(s, s.FX));
        }
        else if (e.Kind == SimEventKind.Land)
        {
            stompChain = 0;
            Stage.Kick(1.32f, 0.68f);
            Fx.AddRing(W(s, s.FX, 0.02f), 0.2f, 0.9f, new Color(0.55f, 0.5f, 0.45f, 0.5f), 0.35f, true);
            Sound.Play("thud", 0.6f, 1.0f, Pan(s, s.FX));
            if (e.A > 0)
            {
                int pts = (int)e.X;
                Hud.AddPopup($"+{pts}", W(s, s.FX, 1.5f), 1.1f, Gold(1.0f), 1.0f + 0.15f * e.A);
                Crowd.Cheer(0.5f * e.A, Stage.Wx(p, s.FX));
                Fx.Burst(W(s, s.FX, 0.6f), Gold(1.6f), 4 + e.A * 4, 5.0f + e.A, 0.2f, 0.9f);
                Fx.Shake(0.04f + 0.03f * e.A);
                Hud.ScorePunch = 1.0f;
                if (e.A >= 3)
                    flashPulse = Math.Max(flashPulse, 0.06f * e.A);
                // 越えた数だけ和音を駆け上がる。段階が高いほど高い所から始める。
                int notes = Math.Min(6, e.A + 1);
                for (int i = 0; i < notes; i++)
                    Sound.Later(i * 0.055f, "pluck", 0.5f, Sound.Note(e.B - 1 + i * 2));
            }
        }
        else if (e.Kind == SimEventKind.Cross)
        {
            Fx.AddRing(W(s, e.X, 1.15f), 0.05f, 0.45f, Gold(2.0f), 0.3f, false);
            Sound.Play("bell", 0.4f, Sound.Note(e.B + 1), Pan(s, e.X));
        }
        else if (e.Kind == SimEventKind.Stomp)
        {
            // 1 回のジャンプの中で続けて踏んだ数 k が増えるほど、演出を盛る (点は変えない)
            stompChain = stompChain + 1;
            int k = stompChain;
            var c = Color.Hex(Models.ShellColors[e.B]);
            var at = W(s, e.X, 0.35f);
            Fx.Burst(at, new Color(c.R * 1.2f, c.G * 1.2f, c.B * 1.2f), 14 + 2 * k, 6.5f + 0.8f * k, 0.2f, 0.6f);
            Fx.Burst(W(s, e.X, 0.2f), Color.Hex(Models.Ink), 6, 4.0f, 0.14f, 0.3f);
            if (k >= 2)
            {
                for (int i = 0; i < Confetti.Count; i++)
                    Fx.Burst(W(s, e.X, 0.6f), Confetti[i], 2 + k, 7.0f + 1.2f * k, 0.16f + 0.02f * k, 1.2f);
            }
            Fx.AddRing(W(s, e.X, 0.03f), 0.3f, 1.4f + 0.45f * k, new Color(1.0f, 1.0f, 1.0f, 0.8f), 0.35f + 0.05f * k, true);
            if (k >= 2)
                Fx.AddRing(W(s, e.X, 0.6f), 0.2f, 1.0f + 0.5f * k, Gold(2.5f), 0.4f, false);
            Stage.Kick(1.35f + 0.05f * k, 0.65f - 0.03f * k);
            // 押して高く跳ねた時は、大きく伸びて高い音で跳ねる
            bool high = s.VY > s.P.StompVy + 0.5f;
            if (high)
            {
                Stage.Kick(0.75f, 1.45f);
                Fx.AddRing(W(s, e.X, 0.6f), 0.15f, 0.9f, new Color(1.0f, 1.0f, 1.0f, 0.7f), 0.25f, false);
            }
            Fx.Shake(0.08f + 0.05f * k);
            chromaPulse = Math.Max(chromaPulse, Math.Min(0.025f, 0.01f + 0.005f * k));
            if (k >= 3)
                flashPulse = Math.Max(flashPulse, 0.1f + 0.04f * k);
            Stage.ZoomPunch = Math.Max(Stage.ZoomPunch, k >= 3 ? 0.05f * Math.Min(k, 6) : 0.0f);
            Stage.ZoomFocus = W(s, s.FX, s.FY + 0.5f);
            freeze = Math.Min(0.13f, 0.045f + 0.017f * k);
            if (k >= 4)
                slowmo = 0.3f + 0.05f * Math.Min(k, 8);
            Hud.AddPopup($"STOMP x{s.Crossed.Count}", W(s, e.X, 1.0f), 0.8f, Color.Hex(Models.Ink), 0.7f + 0.08f * k);
            Crowd.Cheer(k, Stage.Wx(p, e.X));
            if (k >= 2)
                Hud.Praise(k, W(s, s.FX, s.FY + 0.5f));
            // 押して高く跳ねた時は、踏み潰す音を少し高くし、ばねの音を重ねて聞き分けられるようにする
            Sound.Play("squish", 0.8f, high ? 1.18f : 1.0f, Pan(s, e.X));
            if (high)
                Sound.Play("boing", 0.6f, 1.0f, Pan(s, e.X));
            Sound.Play("bell", 0.4f, Sound.Note(1 + 2 * k), Pan(s, e.X));
            if (k >= 2)
                Sound.Play("pluck", 0.4f, Sound.Note(2 * k + 2), Pan(s, e.X));
            if (k >= 3)
            {
                Sound.Play("stab", 0.45f, Sound.Note(k - 1) * 0.5f);
                Sound.Later(0.08f, "bell", 0.3f, Sound.Note(2 * k + 4));
            }
        }
        else if (e.Kind == SimEventKind.Level)
        {
            if (e.A > 1)
                Stage.Kick(1.12f, 0.9f);
            else
            {
                Stage.BootPop = 0.0f;
                Stage.Kick(1.18f, 0.82f);
            }
            Sound.Play("pluck", e.A >= p.Levels ? 0.6f : 0.45f, Sound.Note(e.A * 2 - 2), Pan(s, s.FX));
        }
        else if (e.Kind == SimEventKind.Bounce)
        {
            float x = e.A < 0 ? 0.0f : p.Width;
            Fx.AddRing(W(s, x, s.FY + 0.4f), 0.1f, 0.6f, new Color(0.2f, 0.2f, 0.25f, 0.6f), 0.25f, false);
            Sound.Play("pop", 0.3f, 0.6f, e.A < 0 ? -0.7f : 0.7f);
        }
        else if (e.Kind == SimEventKind.Warn)
        {
            Sound.Play("blip", 0.4f, 1.0f, e.A < 0 ? -0.8f : 0.8f);
        }
        else if (e.Kind == SimEventKind.Death)
        {
            BeginDying(s, e);
        }
    }

    void BeginDying(Sim s, SimEvent e)
    {
        var p = s.P;
        screen = Screen.Dying;
        screenTime = 0.0f;
        shock = ShockSec;
        freeze = ShockSec;
        fallPos = W(s, s.FX, s.FY);
        fallVel = new Vec3(0.0f, 9.0f, -5.5f);
        fallRot = 0.0f;
        hitAt = W(s, s.FX, s.FY + p.FrogR);
        Stage.KillerId = e.A == DeathCause.Spikes.Number() ? -1 : e.B;
        Stage.Kick(0.85f, 1.25f);
        if (e.A == DeathCause.Spikes.Number())
        {
            hitAt = W(s, s.FX, p.Ceiling);
            fallVel = new Vec3(0.0f, 0.0f, -5.5f);
        }
        foreach (var sn in s.Snails)
        {
            if (sn.Id == e.B)
                hitAt = W(s, (s.FX + sn.X) * 0.5f, e.A == DeathCause.Boots.Number() ? Math.Min(s.FY, p.SnailH * 0.5f) : (s.FY + p.FrogR + p.SnailH * 0.5f) * 0.5f);
        }
        Fx.Shake(0.25f);
        Sound.ClearLater();
        Sound.Play("impact", 0.9f, 1.0f, Pan(s, s.FX));
        Sound.Later(ShockSec, "fall", 0.6f, 1.0f);
        if (s.Score > best)
        {
            best = s.Score;
            if (bestLoaded && !Auto())
                _ = Io.SaveText(BestPath, $"{best}");
        }
        SaveRun(s);
    }

    void UpdateDying(float dt)
    {
        if (shock > 0.0f)
        {
            shock = shock - dt;
            return;
        }
        fallVel = new Vec3(fallVel.X, fallVel.Y - 24.0f * dt, fallVel.Z);
        fallPos = fallPos + fallVel * dt;
        fallRot = fallRot + 7.0f * dt;
        if (fallPos.Y < -3.0f)
        {
            screen = Screen.Over;
            screenTime = 0.0f;
            Sound.Later(0.0f, "pluck", 0.45f, Sound.Note(4) * 0.5f);
            Sound.Later(0.12f, "pluck", 0.45f, Sound.Note(2) * 0.5f);
            Sound.Later(0.24f, "pluck", 0.5f, Sound.Note(0) * 0.5f);
        }
    }

    void LoadBest()
    {
        if (bestLoaded)
            return;
        var file = Io.LoadText(BestPath);
        if (file.Status == IoStatus.Pending)
            return;
        bestLoaded = true;
        if (file.Text is { } text && text.Trim().ToIntOrNull() is { } v)
            best = Math.Max(best, v);
    }

    // 人のプレイを記録し、ボットの腕前を合わせるのに使う。
    void SaveRun(Sim s)
    {
        if (Sys.IsWeb() || Auto())
            return;
        var file = Io.LoadText("save/tth/runs.txt");
        var text = file.Text;
        if (file.Status == IoStatus.Pending)
            return;
        string line = $"rules={RulesVersion} seed={runSeed} ticks={s.Tick} score={s.Score} cause={s.Cause.Number()} toggles={toggles.Select(item => $"{item}").Join(",")}\n";
        _ = Io.SaveText("save/tth/runs.txt", $"{text ?? ""}{line}");
    }

    void Draw(float dt)
    {
        var s = sim ?? throw new Exception("no sim");
        var r = Stage.R ?? throw new Exception("no r");
        float dayT = screen == Screen.Title ? Day.TitleTime : s.Time;
        // 開発用: TTH_DAYT=<秒> で一日の時刻を固定する (時刻ごとの絵を見る)。
        if (Args.Value("dayt") is { } fixedDay && fixedDay != "")
            dayT = fixedDay.ToFloatOrNull() ?? 0;
        Stage.Configure(r, Day.At(dayT));
        Stage.Alpha = screen == Screen.Play && freeze <= 0.0f ? (step ?? throw new Exception("no step")).Alpha() : 1.0f;
        chromaPulse = Math.Max(0.0f, chromaPulse - dt * 0.08f);
        flashPulse = Math.Max(0.0f, flashPulse - dt * 1.5f);
        float shockK = screen == Screen.Dying && shock > 0.0f ? shock / ShockSec : 0.0f;
        bool dead = screen == Screen.Dying || screen == Screen.Over;
        r.Chroma = chromaPulse + 0.03f * shockK;
        r.Flash = Math.Min(0.8f, flashPulse + 0.7f * shockK * shockK);
        r.Desaturate = dead ? (shock > 0.0f ? 0.35f : 0.55f) : 0.0f;
        Stage.Shake = Fx.ShakeOffset();
        float fx = Stage.Wx(s.P, s.FX);
        Cam.TitleK = EaseInOut(titleK);
        Cam.HitAt = hitAt;
        r.Begin(Cam.Make(fx, s.FY));
        Stage.DrawStatic(r, screen == Screen.Play ? s : null);
        bool dying = screen == Screen.Dying || screen == Screen.Over;
        Crowd.Draw(r, Stage.Paper(), fx, dying, Stage.Dim);
        if (screen != Screen.Title)
        {
            Stage.DrawSnails(r, s, freeze > 0.0f ? 0.0f : dt, freeze > 0.0f);
            if (screen == Screen.Play)
                Stage.DrawPath(r, s);
        }
        float gray = dying ? 1.0f : 0.0f;
        Stage.DrawFrog(r, s, dying, fallPos, fallRot, gray);
        Fx.Draw(r);
        r.End();
        var vp = r.ViewProj ?? Mat4.Identity;
        // 開発用: TTH_NOHUD=1 で文字を描かない。TTH_COVER=1 で表紙のロゴを窓の大きさで描く (表紙の絵を撮る時)。
        if (Args.Value("cover") != null)
            DrawCover();
        else if (Args.Value("nohud") == null)
            DrawHud(s, vp);
    }

    static float EaseInOut(float t) => t * t * (3.0f - 2.0f * t);

    SpriteBatch? coverBatch = null;

    // 表紙: 窓の大きさの論理 px で、左にロゴと副題を描く。
    void DrawCover()
    {
        var (w, h) = Gfx.Size();
        var cb = coverBatch ?? new SpriteBatch { Key = "tth/cover", LogicalW = w, LogicalH = h };
        coverBatch = cb;
        Gfx.BeginPass(new PassOptions { Target = Gfx.MainTex, Load = GfxLoadAction.Load });
        cb.Begin();
        float s = h / 1000.0f;
        float cx = w * 0.3f;
        float yBoots = Logo.Draw(cb, cx, 150.0f * s, 1.3f * s, 1.0f, 1.0f);
        cb.Flush();
        cb.Begin();
        Logo.Line(cb, "HOLD TO GROW  /  RELEASE TO HOP", cx, yBoots + 90.0f * s, 52.0f * s, Color.Hex(Models.Ink));
        cb.Flush();
        Gfx.EndPass();
    }

    // かたつむりが現れる予告: 出てくる遊ぶ面の端から、殻の色の柔らかい光がにじむ。現れる時が近いほど強く大きくなる。
    // 細い白い矢印を内向きに添える。同じ端に重なったら上へ積む。
    static void DrawWarnings(Sim s, Mat4 vp)
    {
        int left = 0;
        int right = 0;
        foreach (var w in s.Pending)
        {
            // TODO(tcs): take left++ out of the expression
            // TODO(tcs): take right++ out of the expression
            int n = w.Edge < 0 ? left++ : right++;
            if (Hud.Project(vp, W(s, w.Edge < 0 ? 0.0f : s.P.Width, 0.45f)) is not { } at)
                continue;
            float k = 1.0f - MathUtil.Saturate(w.Timer / s.P.WarnSec);
            float pulse = 0.85f + 0.15f * Math.Sin(Stage.Time * 12.0f);
            float ex = at.X;
            float cy = at.Y - n * 90.0f;
            var c = Color.Hex(Models.ShellColors[w.Kind]);
            for (int i = 0; i < 4; i++)
            {
                float r = (55.0f + 32.0f * i) * (0.75f + 0.35f * k);
                float a = (0.12f + 0.3f * k) * (1.0f - i * 0.22f) * pulse;
                Hud.Disc(ex, cy, r, new Color(c.R, c.G, c.B, a));
            }
            Hud.Layer();
            float dir = w.Edge < 0 ? 1.0f : -1.0f;
            float ax = ex + dir * (22.0f + 10.0f * k);
            var arrow = new Color(1.0f, 1.0f, 1.0f, 0.55f + 0.4f * k);
            Hud.Ray(ax, cy, dir > 0 ? 2.356f : -0.785f, 0.0f, 16.0f, 4.0f, arrow);
            Hud.Ray(ax, cy, dir > 0 ? -2.356f : 0.785f, 0.0f, 16.0f, 4.0f, arrow);
        }
    }

    void DrawHud(Sim s, Mat4 vp)
    {
        var ink = Color.Hex(Models.Ink);
        var gold = Color.Hex(Models.Gold);
        Hud.Begin();
        float cx = Hud.LW * 0.5f;
        float left = cx - Hud.ColW * 0.5f;
        if (showFps)
            Hud.DrawText($"{(int)Sys.ActualFps()} FPS", left + 80.0f, 50.0f, 36.0f, new Color(0.9f, 0.2f, 0.2f), false);
        if (muted)
            Hud.DrawText("MUTED (M)", left + 90.0f, 96.0f, 32.0f, new Color(ink.R, ink.G, ink.B, 0.55f), false);
        if (screen == Screen.Title)
        {
            float a = 1.0f - MathUtil.Saturate((1.0f - titleK) * 3.0f);
            // 題名が出ると、BOOTS の文字が縦に伸びて現れ、その後はゆっくり息をする
            float grow = Stage.EaseOutBack(MathUtil.Saturate(titleTime / 0.9f)) + 0.04f * Math.Sin(titleTime * 2.2f);
            Hud.Layer();
            float yBoots = Logo.Draw(Hud.Batch(), cx, 110.0f, 1.1f, grow, a);
            Hud.Layer();
            float blink = Math.Sin(screenTime * 5.0f) * 0.5f + 0.5f;
            Hud.DrawText("HOLD TO GROW  /  RELEASE TO HOP", cx, yBoots + 90.0f, 42.0f, new Color(ink.R, ink.G, ink.B, 0.75f * a), false);
            Hud.DrawText("TAP TO START", cx, yBoots + 200.0f, 72.0f, new Color(ink.R, ink.G, ink.B, (0.35f + 0.65f * blink) * a), false);
            if (best > 0)
                Hud.DrawText($"BEST {best}", cx, 1230.0f, 48.0f, new Color(ink.R, ink.G, ink.B, 0.6f * a), false);
            Hud.End();
            return;
        }

        float punch = 1.0f + 0.25f * Hud.ScorePunch;
        Hud.DrawText($"{s.Score}", cx, 140.0f, 120.0f * punch, ink, true);
        Hud.DrawText($"BEST {Math.Max(best, s.Score)}", left + Hud.ColW - 90.0f, 60.0f, 36.0f, new Color(ink.R, ink.G, ink.B, 0.55f), false);

        if (screen == Screen.Play && s.State == FrogState.Air && s.Crossed.Count > 0)
        {
            if (Hud.Project(vp, W(s, s.FX, s.FY + 1.6f)) is { } sp)
                Hud.DrawText($"x{s.Crossed.Count}", sp.X, sp.Y, 60.0f + 12.0f * s.Crossed.Count, gold, true);
        }
        if (screen == Screen.Play && s.State == FrogState.Growing)
        {
            if (Hud.Project(vp, W(s, s.FX - s.Facing * 0.75f, s.FY + 0.3f)) is { } sp)
                Hud.DrawText($"L{s.LevelOf(s.Boot)}", sp.X, sp.Y, 54.0f, gold, true);
        }
        if (screen == Screen.Play)
            DrawWarnings(s, vp);
        DrawIdleHint(s, vp);
        Hud.DrawPopups(vp);
        Hud.DrawPraise(vp);

        if (screen == Screen.Dying && shock > 0.0f)
        {
            Hud.Layer();
            float k = 1.0f - shock / ShockSec;
            if (Hud.Project(vp, hitAt) is { } hp)
            {
                for (int i = 0; i < 18; i++)
                {
                    float a = i * 0.349f + 0.1f;
                    float r0 = 60.0f + 500.0f * k;
                    float r1 = r0 + 120.0f + 200.0f * (1.0f - k);
                    Hud.Ray(hp.X, hp.Y, a, r0, r1, 10.0f * (1.0f - k) + 2.0f, ink);
                }
            }
        }
        if (screen == Screen.Over)
        {
            Hud.Layer();
            float a = MathUtil.Saturate(screenTime * 4.0f);
            Hud.Rect(0, 430, Hud.LW, 330, new Color(0.96f, 0.94f, 0.9f, 0.85f * a));
            Hud.DrawText("GAME OVER", cx, 560.0f, 130.0f, new Color(ink.R, ink.G, ink.B, a), true);
            Hud.DrawText($"{s.Score}", cx, 660.0f, 90.0f, new Color(0.85f, 0.6f, 0.1f, a), false);
            if (s.Score >= best && s.Score > 0)
                Hud.DrawText("NEW BEST!", cx, 720.0f, 48.0f, new Color(0.9f, 0.3f, 0.2f, a), false);
            if (screenTime > 0.4f)
                Hud.DrawText("TAP TO RETRY", cx, 880.0f, 64.0f, ink, false);
        }
        Hud.End();
    }
}
