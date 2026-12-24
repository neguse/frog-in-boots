// ゲームの規則だけを持つシミュレーション。
// 描画と入力の機器に触らないので、lub のゲームと dotnet のボット実行の両方が同じ規則で動く。
// 時間は 60 Hz の固定 tick で進め、乱数も自前の xorshift32 なので、seed と入力の列が同じなら結果も同じになる。

enum FrogState { Ground , Growing , Air , Dead  }

enum DeathCause { None , Body , Boots , Spikes , Thorns  }

static class DeathCauseNumbers
{
    public static int Number(this DeathCause name) => name switch
    {
        DeathCause.None => 0,
        DeathCause.Body => 1,
        DeathCause.Boots => 2,
        DeathCause.Spikes => 3,
        DeathCause.Thorns => 4,
    };
}

enum SimEventKind { Launch , Land , Cross , Death , Warn , Spawn , Bounce , Level , Exit , Halt , Go , Stomp  }

// A, B, X は種類ごとの値: Launch (段階, -, ブーツの長さ)、Land (越えた数, 段階, 得点)、Cross (かたつむりの id, 越えた数, x)、
// Death (原因, かたつむりの id, x)、Warn / Spawn (端 -1 か 1, 色, -)、Level (段階, -, ブーツの長さ)、Exit / Halt / Go (かたつむりの id, -, x)、
// Stomp (かたつむりの id, 色, x)。
record struct SimEvent(SimEventKind Kind, int A, int B, float X);

// Move か Stop が 0 の色は止まらない。Thorny の色は踏めない。
record struct SnailKind(float Speed, float Move, float Stop, float Unlock, float Weight, bool Thorny);

record struct Snail(
    int Id,
    int Kind,
    float X,
    int Dir,
    bool Moving,
    float Timer,
    // カエルから見た向き (-1 は左、1 は右)。空中で符号が変わったら越えたことになる。
    int Side);


record struct PendingSpawn(int Edge, int Kind, float Timer);


class SimParams
{
    public float Width = 9.0f;
    // 天井のトゲの先の高さ。カエルの頭 (足から HeadH) が届いたら死ぬ。
    public float Ceiling = 10.25f;
    public float HeadH = 0.8f;
    public float FrogR = 0.3f;
    public float BootHalfW = 0.2f;
    public float SnailHalfW = 0.4f;
    public float SnailH = 0.55f;
    public float GrowSpeed = 5.5f;
    public float Gravity = 22.0f;
    public float Vx0 = 3.0f;
    public float VxPerBoot = 0.3f;
    public float Vy0 = 8.6f;
    // 地面に着いてから、ブーツを伸ばせるようになるまでの秒 (着地硬直)。踏んで跳ね上がった時はかからない。
    public float LandLag = 0.25f;
    // 殻を踏んだ時に跳ね上がる上向きの速さ。押していれば StompVyHeld で高く跳ねる (跳ね返り中に着地点を選べる)。
    public float StompVy = 8.0f;
    public float StompVyHeld = 11.0f;
    // 踏む判定は見た目に合わせて、死ぬ判定より広くする。殻の中心から横にこの距離まで、殻の上の線からこの高さまでの足で踏める。
    public float StompReachX = 0.75f;
    public float StompReachY = 0.2f;
    public int Levels = 5;
    public int PointsPerSnail = 10;
    public int PointsPerLevel = 10;
    public float WarnSec = 1.0f;
    // 画面にいるかたつむりの目標の数は 1 + floor(sqrt(時間 / SpawnTau)) で増え、MaxSnails で止まる。
    // 目標より少なければ、前に現れてから SpawnGap 秒たった所で次を予告する。
    public float SpawnTau = 6.0f;
    public int MaxSnails = 6;
    public float SpawnGap = 1.5f;
    public float SafeEdgeDist = 2.0f;
    public List<SnailKind> Kinds = [
        // 緑: ゆっくり、止まらない
        new SnailKind(0.6f, 0.0f, 0.0f, 0.0f, 1.0f, false),
        // 黄: 速い、止まらない
        new SnailKind(1.4f, 0.0f, 0.0f, 15.0f, 0.7f, false),
        // 青: 進むと止まるを繰り返す
        new SnailKind(1.0f, 1.4f, 1.4f, 30.0f, 0.7f, false),
        // 赤: 止まって身構え、短く突進する
        new SnailKind(3.0f, 0.5f, 1.2f, 50.0f, 0.5f, false),
        // 紫: 殻にトゲがあり踏めない。ゆっくり、止まらない
        new SnailKind(0.7f, 0.0f, 0.0f, 40.0f, 0.6f, true),
    ];
}

class Sim
{
    public const float Dt = 1.0f / 60.0f;

    public required SimParams P;
    public int Tick = 0;
    public float Time = 0;
    public int Score = 0;
    public int Jumps = 0;
    public int BestCombo = 0;
    public int Stomps = 0;
    public DeathCause Cause = DeathCause.None;
    public FrogState DiedIn = FrogState.Ground;
    public int KillerId = -1;

    public FrogState State = FrogState.Ground;
    public required float FX;
    public float FY = 0;
    // 前の tick の足の高さ (踏んだかを、足が殻の上の線を通り過ぎたかで決める)。
    public float PrevFY = 0;
    // この tick に押しているか (踏んだ時の跳ね上がりの高さを決める)。
    public bool Held = false;
    public float VX = 0;
    public float VY = 0;
    public int Facing = 1;
    public float Boot = 0;
    public float Lag = 0;
    public int LaunchLevel = 0;
    public List<int> Crossed = [];

    public List<Snail> Snails = [];
    public List<PendingSpawn> Pending = [];
    public float SpawnIn = 0;
    public int NextId = 1;
    public required int Rng;

    public List<SimEvent> Events = [];

    public static Sim Make(int seed, SimParams p)
    {
        var sim = new Sim { P = p, Rng = seed == 0 ? 0x12345678 : seed, FX = p.Width * 0.3f };
        // 最初のかたつむりは遅い色で、カエルから遠い端から出る。
        sim.Pending.Add(new PendingSpawn(1, 0, p.WarnSec));
        sim.Events.Add(new SimEvent(SimEventKind.Warn, 1, 0, 0.0f));
        sim.SpawnIn = p.SpawnGap;
        return sim;
    }

    public Sim Clone()
    {
        var c = Sim.Make(1, P);
        c.Tick = Tick;
        c.Time = Time;
        c.Score = Score;
        c.Jumps = Jumps;
        c.BestCombo = BestCombo;
        c.Stomps = Stomps;
        c.Cause = Cause;
        c.DiedIn = DiedIn;
        c.KillerId = KillerId;
        c.State = State;
        c.FX = FX;
        c.FY = FY;
        c.PrevFY = PrevFY;
        c.Held = Held;
        c.VX = VX;
        c.VY = VY;
        c.Facing = Facing;
        c.Boot = Boot;
        c.Lag = Lag;
        c.LaunchLevel = LaunchLevel;
        c.Crossed = [.. Crossed];
        c.Snails = [.. Snails];
        c.Pending = [.. Pending];
        c.SpawnIn = SpawnIn;
        c.NextId = NextId;
        c.Rng = Rng;
        c.Events = [];
        return c;
    }

    public bool Dead() => State == FrogState.Dead;

    public float NextFloat()
    {
        Rng = Rng ^ (Rng << 13);
        Rng = Rng ^ ((Rng >> 17) & 0x7FFF);
        Rng = Rng ^ (Rng << 5);
        return (Rng & 0xffff) / 65536.0f;
    }

    // トゲに届かずに伸ばせる長さ。
    public float SafeBoot() => P.Ceiling - P.HeadH;

    // ブーツの長さの段階 (1..Levels)。長さ 0 の跳びも 1。トゲの手前の 1 区間が最高の段階。
    public int LevelOf(float boot)
    {
        int l = 1 + (int)Math.Floor(boot / SafeBoot() * P.Levels);
        return Math.Clamp(l, 1, P.Levels);
    }

    // 段階 k (1..Levels-1) が始まる長さ。
    public float LevelStart(int k) => SafeBoot() * k / P.Levels;

    public float LaunchVx(float boot) => P.Vx0 + P.VxPerBoot * boot;

    // 高い所から跳ぶほど上向きの初速を抑え、跳んだ後に頭がトゲに届かないようにする。
    public float LaunchVy(float boot)
    {
        float room = Math.Max(0.0f, SafeBoot() - 0.2f - boot);
        return Math.Min(P.Vy0, Math.Sqrt(2.0f * P.Gravity * room));
    }

    public void Step(bool held)
    {
        Events.Clear();
        if (State == FrogState.Dead)
            return;
        Tick = Tick + 1;
        Time = Time + Dt;

        PrevFY = FY;
        Held = held;
        StepFrog(held);
        if (State == FrogState.Dead)
            return;
        StepSnails();
        StepSpawns();
        CheckCross();
        CheckStomp();
        CheckHit();
    }

    void StepFrog(bool held)
    {
        if (State == FrogState.Ground)
        {
            Lag = Math.Max(0.0f, Lag - Dt);
            if (held && Lag <= 0.0f)
            {
                State = FrogState.Growing;
                Boot = 0.0f;
                Events.Add(new SimEvent(SimEventKind.Level, 1, 0, 0.0f));
            }
        }
        if (State == FrogState.Growing)
        {
            if (held)
            {
                int before = LevelOf(Boot);
                Boot = Boot + P.GrowSpeed * Dt;
                FY = Boot;
                int after = LevelOf(Boot);
                if (after != before)
                    Events.Add(new SimEvent(SimEventKind.Level, after, 0, Boot));
                if (FY + P.HeadH >= P.Ceiling)
                    Die(DeathCause.Spikes, -1);
                return;
            }
            LaunchLevel = LevelOf(Boot);
            VX = Facing * LaunchVx(Boot);
            VY = LaunchVy(Boot);
            Events.Add(new SimEvent(SimEventKind.Launch, LaunchLevel, 0, Boot));
            Boot = 0.0f;
            State = FrogState.Air;
            Jumps = Jumps + 1;
            Crossed.Clear();
            for (int i = 0; i < Snails.Count; i++)
            {
                var s = Snails[i];
                s = s with { Side = FX < s.X ? -1 : 1 };
                Snails[i] = s;
            }
        }
        if (State == FrogState.Air)
        {
            VY = VY - P.Gravity * Dt;
            FX = FX + VX * Dt;
            FY = FY + VY * Dt;
            float lo = P.FrogR;
            float hi = P.Width - P.FrogR;
            if (FX < lo)
            {
                FX = lo + (lo - FX);
                VX = -VX;
                Facing = 1;
                Events.Add(new SimEvent(SimEventKind.Bounce, -1, 0, FY));
            }
            else if (FX > hi)
            {
                FX = hi - (FX - hi);
                VX = -VX;
                Facing = -1;
                Events.Add(new SimEvent(SimEventKind.Bounce, 1, 0, FY));
            }
            if (FY <= 0.0f && VY < 0.0f)
                Land(held);
        }
    }

    void Land(bool held)
    {
        FY = 0.0f;
        VX = 0.0f;
        VY = 0.0f;
        int n = Crossed.Count;
        int pts = n * P.PointsPerSnail + LaunchLevel * n * P.PointsPerLevel;
        Score = Score + pts;
        if (n > BestCombo)
            BestCombo = n;
        Events.Add(new SimEvent(SimEventKind.Land, n, LaunchLevel, pts));
        Crossed.Clear();
        State = FrogState.Ground;
        Lag = P.LandLag;
    }

    public static bool Stops(SnailKind k) => k.Move > 0.0f && k.Stop > 0.0f;

    void StepSnails()
    {
        for (int i = Snails.Count - 1; i >= 0; i--)
        {
            var s = Snails[i];
            var k = P.Kinds[s.Kind];
            if (s.Moving)
                s = s with { X = s.X + s.Dir * k.Speed * Dt };
            if (Stops(k))
            {
                s = s with { Timer = s.Timer - Dt };
                if (s.Timer <= 0.0f)
                {
                    s = s with { Moving = !s.Moving };
                    s = s with { Timer = s.Timer + (s.Moving ? k.Move : k.Stop) };
                    Events.Add(new SimEvent(s.Moving ? SimEventKind.Go : SimEventKind.Halt, s.Id, 0, s.X));
                }
            }
            if ((s.Dir > 0 && s.X > P.Width + P.SnailHalfW) || (s.Dir < 0 && s.X < -P.SnailHalfW))
            {
                Snails.RemoveAt(i);
                Events.Add(new SimEvent(SimEventKind.Exit, s.Id, 0, s.X));
                continue;
            }
            Snails[i] = s;
        }
    }

    public int TargetCount()
    {
        int n = 1 + (int)Math.Floor(Math.Sqrt(Time / P.SpawnTau));
        return Math.Min(P.MaxSnails, n);
    }

    int PickKind()
    {
        float total = 0.0f;
        for (int i = 0; i < P.Kinds.Count; i++)
        {
            if (Time >= P.Kinds[i].Unlock)
                total = total + P.Kinds[i].Weight;
        }
        float r = NextFloat() * total;
        for (int i = 0; i < P.Kinds.Count; i++)
        {
            if (Time < P.Kinds[i].Unlock)
                continue;
            r = r - P.Kinds[i].Weight;
            if (r < 0.0f)
                return i;
        }
        return 0;
    }

    void StepSpawns()
    {
        SpawnIn = Math.Max(0.0f, SpawnIn - Dt);
        if (SpawnIn <= 0.0f && Snails.Count + Pending.Count < TargetCount())
        {
            int edge = NextFloat() < 0.5f ? -1 : 1;
            // カエルが端の近くにいたら、反対の端から出す。
            if (FX < P.SafeEdgeDist)
                edge = 1;
            else if (FX > P.Width - P.SafeEdgeDist)
                edge = -1;
            int kind = PickKind();
            Pending.Add(new PendingSpawn(edge, kind, P.WarnSec));
            Events.Add(new SimEvent(SimEventKind.Warn, edge, kind, 0.0f));
            SpawnIn = P.SpawnGap;
        }
        for (int i = Pending.Count - 1; i >= 0; i--)
        {
            var p = Pending[i];
            p = p with { Timer = p.Timer - Dt };
            float edgeX = p.Edge < 0 ? 0.0f : P.Width;
            // カエルが出口の近くにいる間は出さずに待つ。
            if (p.Timer <= 0.0f && Math.Abs(FX - edgeX) > P.SafeEdgeDist)
            {
                var k = P.Kinds[p.Kind];
                var s = new Snail(0, 0, 0, 0, false, 0, 0);
                s = s with { Id = NextId };
                NextId = NextId + 1;
                s = s with { Kind = p.Kind, X = p.Edge < 0 ? -P.SnailHalfW : P.Width + P.SnailHalfW, Dir = -p.Edge, Moving = true, Timer = k.Move };
                s = s with { Side = FX < s.X ? -1 : 1 };
                Snails.Add(s);
                Pending.RemoveAt(i);
                Events.Add(new SimEvent(SimEventKind.Spawn, p.Edge, p.Kind, s.X));
                continue;
            }
            Pending[i] = p;
        }
    }

    void CheckCross()
    {
        for (int i = 0; i < Snails.Count; i++)
        {
            var s = Snails[i];
            int side = FX < s.X ? -1 : 1;
            if (State == FrogState.Air && side != s.Side && !Crossed.Contains(s.Id))
            {
                Crossed.Add(s.Id);
                Events.Add(new SimEvent(SimEventKind.Cross, s.Id, Crossed.Count, s.X));
            }
            s = s with { Side = side };
            Snails[i] = s;
        }
    }

    // 落ちてくる足が、この tick で殻の上の線を通り過ぎたら、いちばん近いかたつむりを踏む。
    void CheckStomp()
    {
        if (State != FrogState.Air || VY >= 0.0f)
            return;
        if (PrevFY < P.SnailH - 0.05f || FY > P.SnailH + P.StompReachY)
            return;
        int best = -1;
        float bestD = P.StompReachX;
        for (int i = 0; i < Snails.Count; i++)
        {
            var s = Snails[i];
            if (P.Kinds[s.Kind].Thorny)
                continue;
            float d = Math.Abs(FX - s.X);
            if (d < bestD)
            {
                best = i;
                bestD = d;
            }
        }
        if (best >= 0)
            Stomp(best);
    }

    void CheckHit()
    {
        float cy = FY + P.FrogR;
        for (int i = 0; i < Snails.Count; i++)
        {
            var s = Snails[i];
            float x0 = s.X - P.SnailHalfW;
            float x1 = s.X + P.SnailHalfW;
            float nx = Math.Clamp(FX, x0, x1);
            float ny = Math.Clamp(cy, 0.0f, P.SnailH);
            float dx = FX - nx;
            float dy = cy - ny;
            if (dx * dx + dy * dy < P.FrogR * P.FrogR)
            {
                bool fromAbove = State == FrogState.Air && VY < 0.0f && cy >= P.SnailH - 0.1f;
                Die(fromAbove && P.Kinds[s.Kind].Thorny ? DeathCause.Thorns : DeathCause.Body, s.Id);
                return;
            }
            if (State == FrogState.Growing && FX + P.BootHalfW > x0 && FX - P.BootHalfW < x1)
            {
                Die(DeathCause.Boots, s.Id);
                return;
            }
        }
    }

    // 踏んだかたつむりを倒し、越えた数に入れて、カエルを跳ね上げる。数は地面に着くまで続く。
    void Stomp(int i)
    {
        var s = Snails[i];
        if (!Crossed.Contains(s.Id))
            Crossed.Add(s.Id);
        Snails.RemoveAt(i);
        Stomps = Stomps + 1;
        FY = Math.Max(FY, P.SnailH);
        VY = Held ? P.StompVyHeld : P.StompVy;
        Events.Add(new SimEvent(SimEventKind.Stomp, s.Id, s.Kind, s.X));
    }

    void Die(DeathCause cause, int id)
    {
        DiedIn = State;
        State = FrogState.Dead;
        Cause = cause;
        KillerId = id;
        Events.Add(new SimEvent(SimEventKind.Death, cause.Number(), id, FX));
    }

    // 今の高さで離したときの軌跡を、かたつむりを無視して先読みする (表示用)。
    public void PredictPath(List<float> outXY, int maxPoints)
    {
        outXY.Clear();
        float x = FX;
        float y = FY;
        float vx = Facing * LaunchVx(Boot);
        float vy = LaunchVy(Boot);
        float lo = P.FrogR;
        float hi = P.Width - P.FrogR;
        for (int i = 0; i < 600 && outXY.Count < maxPoints * 2; i++)
        {
            vy = vy - P.Gravity * Dt;
            x = x + vx * Dt;
            y = y + vy * Dt;
            if (x < lo)
            {
                x = lo + (lo - x);
                vx = -vx;
            }
            else if (x > hi)
            {
                x = hi - (x - hi);
                vx = -vx;
            }
            if (y <= 0.0f && vy < 0.0f)
            {
                outXY.Add(x);
                outXY.Add(0.0f);
                return;
            }
            outXY.Add(x);
            outXY.Add(y);
        }
    }
}
