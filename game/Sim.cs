// ゲームの規則だけを持つシミュレーション。
// 描画と入力の機器に触らないので、lub のゲームと dotnet のボット実行の両方が同じ規則で動く。
// 時間は 60 Hz の固定 tick で進め、乱数も自前の xorshift32 なので、seed と入力の列が同じなら結果も同じになる。

using System;
using System.Collections.Generic;

public enum FrogState { Ground = 0, Growing = 1, Air = 2, Dead = 3 }

public enum DeathCause { None = 0, Body = 1, Boots = 2 }

public enum SimEventKind { Launch = 1, Land = 2, Cross = 3, Death = 4, Warn = 5, Spawn = 6, Bounce = 7, Level = 8, Turn = 9, Halt = 10, Go = 11 }

// A, B, X は種類ごとの値: Launch (段階, -, ブーツの長さ)、Land (越えた数, 段階, 得点)、Cross (かたつむりの id, 越えた数, -)、
// Death (原因, かたつむりの id, -)、Warn / Spawn (壁 -1 か 1, 色, -)、Level (段階, -, -)、Turn / Halt / Go (かたつむりの id, -, -)。
public readonly record struct SimEvent(SimEventKind Kind, int A, int B, float X);

public readonly record struct SnailKind(float Speed, float Move, float Stop, float Unlock, float Weight);

public struct Snail
{
    public int Id;
    public int Kind;
    public float X;
    public int Dir;
    public bool Moving;
    public float Timer;
    // カエルから見た向き (-1 は左、1 は右)。空中で符号が変わったら越えたことになる。
    public int Side;
}

public struct PendingSpawn
{
    public int Wall;
    public int Kind;
    public float Timer;
}

public sealed class SimParams
{
    public float Width = 9.0f;
    public float FrogR = 0.3f;
    public float BootHalfW = 0.2f;
    public float SnailHalfW = 0.4f;
    public float SnailH = 0.55f;
    public float BootMax = 9.0f;
    public float GrowSpeed = 7.0f;
    public float Gravity = 30.0f;
    public float Vx0 = 3.5f;
    public float VxPerBoot = 0.35f;
    public float Vy0 = 10.0f;
    public int Levels = 5;
    public int PointsPerSnail = 10;
    public int PointsPerLevel = 10;
    public float WarnSec = 1.2f;
    public float SpawnGap = 1.5f;
    public float SpawnTau = 8.0f;
    public int MaxSnails = 8;
    public float SafeWallDist = 2.0f;
    public float Jitter = 0.15f;
    public List<SnailKind> Kinds = new List<SnailKind>
    {
        new SnailKind(1.0f, 1.6f, 1.0f, 0.0f, 1.0f),
        new SnailKind(2.4f, 0.6f, 1.2f, 20.0f, 0.6f),
        new SnailKind(1.5f, 2.2f, 0.4f, 45.0f, 0.6f),
    };
}

public sealed class Sim
{
    public const float Dt = 1.0f / 60.0f;

    public SimParams P;
    public int Tick;
    public float Time;
    public int Score;
    public int Jumps;
    public int BestCombo;
    public DeathCause Cause;
    public FrogState DiedIn;
    public int KillerId = -1;

    public FrogState State;
    public float FX;
    public float FY;
    public float VX;
    public float VY;
    public int Facing = 1;
    public float Boot;
    public int LaunchLevel;
    public List<int> Crossed = new List<int>();

    public List<Snail> Snails = new List<Snail>();
    public List<PendingSpawn> Pending = new List<PendingSpawn>();
    public float SpawnCooldown;
    public int NextId = 1;
    public int Rng;

    public List<SimEvent> Events = new List<SimEvent>();

    public Sim(int seed, SimParams p)
    {
        P = p;
        Rng = seed == 0 ? 0x12345678 : seed;
        FX = p.Width * 0.3f;
        // 最初のかたつむりは遅い色で、カエルから遠い壁から出る。
        Pending.Add(new PendingSpawn { Wall = 1, Kind = 0, Timer = p.WarnSec });
        Events.Add(new SimEvent(SimEventKind.Warn, 1, 0, 0.0f));
    }

    public Sim Clone()
    {
        var c = new Sim(1, P);
        c.Tick = Tick;
        c.Time = Time;
        c.Score = Score;
        c.Jumps = Jumps;
        c.BestCombo = BestCombo;
        c.Cause = Cause;
        c.DiedIn = DiedIn;
        c.KillerId = KillerId;
        c.State = State;
        c.FX = FX;
        c.FY = FY;
        c.VX = VX;
        c.VY = VY;
        c.Facing = Facing;
        c.Boot = Boot;
        c.LaunchLevel = LaunchLevel;
        c.Crossed = new List<int>(Crossed);
        c.Snails = new List<Snail>(Snails);
        c.Pending = new List<PendingSpawn>(Pending);
        c.SpawnCooldown = SpawnCooldown;
        c.NextId = NextId;
        c.Rng = Rng;
        c.Events = new List<SimEvent>();
        return c;
    }

    public bool Dead => State == FrogState.Dead;

    public float NextFloat()
    {
        Rng = Rng ^ (Rng << 13);
        Rng = Rng ^ ((Rng >> 17) & 0x7FFF);
        Rng = Rng ^ (Rng << 5);
        return (Rng & 0xffff) / 65536.0f;
    }

    // ブーツの長さの段階 (1..Levels)。長さ 0 の跳びも 1。
    public int LevelOf(float boot)
    {
        int l = 1 + (int)Math.Floor(boot / P.BootMax * P.Levels);
        return Math.Clamp(l, 1, P.Levels);
    }

    public float LaunchVx(float boot) => P.Vx0 + P.VxPerBoot * boot;

    public void Step(bool held)
    {
        Events.Clear();
        if (State == FrogState.Dead)
            return;
        Tick = Tick + 1;
        Time = Time + Dt;

        StepFrog(held);
        StepSnails();
        StepSpawns();
        CheckCross();
        CheckHit();
    }

    void StepFrog(bool held)
    {
        if (State == FrogState.Ground)
        {
            if (held)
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
                Boot = Math.Min(P.BootMax, Boot + P.GrowSpeed * Dt);
                FY = Boot;
                int after = LevelOf(Boot);
                if (after != before)
                    Events.Add(new SimEvent(SimEventKind.Level, after, 0, Boot));
                return;
            }
            LaunchLevel = LevelOf(Boot);
            VX = Facing * LaunchVx(Boot);
            VY = P.Vy0;
            Events.Add(new SimEvent(SimEventKind.Launch, LaunchLevel, 0, Boot));
            Boot = 0.0f;
            State = FrogState.Air;
            Jumps = Jumps + 1;
            Crossed.Clear();
            for (int i = 0; i < Snails.Count; i++)
            {
                var s = Snails[i];
                s.Side = FX < s.X ? -1 : 1;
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
        if (held)
        {
            State = FrogState.Growing;
            Boot = 0.0f;
            Events.Add(new SimEvent(SimEventKind.Level, 1, 0, 0.0f));
        }
    }

    void StepSnails()
    {
        float lo = P.SnailHalfW;
        float hi = P.Width - P.SnailHalfW;
        for (int i = 0; i < Snails.Count; i++)
        {
            var s = Snails[i];
            var k = P.Kinds[s.Kind];
            if (s.Moving)
            {
                s.X = s.X + s.Dir * k.Speed * Dt;
                if (s.X < lo)
                {
                    s.X = lo + (lo - s.X);
                    s.Dir = 1;
                    Events.Add(new SimEvent(SimEventKind.Turn, s.Id, 0, s.X));
                }
                else if (s.X > hi)
                {
                    s.X = hi - (s.X - hi);
                    s.Dir = -1;
                    Events.Add(new SimEvent(SimEventKind.Turn, s.Id, 0, s.X));
                }
            }
            s.Timer = s.Timer - Dt;
            if (s.Timer <= 0.0f)
            {
                s.Moving = !s.Moving;
                s.Timer = s.Timer + Duration(k, s.Moving);
                Events.Add(new SimEvent(s.Moving ? SimEventKind.Go : SimEventKind.Halt, s.Id, 0, s.X));
            }
            Snails[i] = s;
        }
    }

    float Duration(SnailKind k, bool moving)
    {
        float d = moving ? k.Move : k.Stop;
        return d * (1.0f + P.Jitter * (NextFloat() * 2.0f - 1.0f));
    }

    public int TargetCount()
    {
        int n = 1 + (int)Math.Floor((float)Math.Sqrt(Time / P.SpawnTau));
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
        SpawnCooldown = Math.Max(0.0f, SpawnCooldown - Dt);
        if (Snails.Count + Pending.Count < TargetCount() && SpawnCooldown <= 0.0f)
        {
            int wall = FX < P.Width * 0.5f ? 1 : -1;
            int kind = PickKind();
            Pending.Add(new PendingSpawn { Wall = wall, Kind = kind, Timer = P.WarnSec });
            Events.Add(new SimEvent(SimEventKind.Warn, wall, kind, 0.0f));
            SpawnCooldown = P.SpawnGap;
        }
        for (int i = Pending.Count - 1; i >= 0; i--)
        {
            var p = Pending[i];
            p.Timer = p.Timer - Dt;
            float x = p.Wall < 0 ? P.SnailHalfW : P.Width - P.SnailHalfW;
            // カエルが出口の近くにいる間は出さずに待つ。
            if (p.Timer <= 0.0f && Math.Abs(FX - x) > P.SafeWallDist)
            {
                var s = new Snail();
                s.Id = NextId;
                NextId = NextId + 1;
                s.Kind = p.Kind;
                s.X = x;
                s.Dir = -p.Wall;
                s.Moving = true;
                s.Timer = Duration(P.Kinds[p.Kind], true);
                s.Side = FX < x ? -1 : 1;
                Snails.Add(s);
                Pending.RemoveAt(i);
                Events.Add(new SimEvent(SimEventKind.Spawn, p.Wall, p.Kind, x));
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
            s.Side = side;
            Snails[i] = s;
        }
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
                Die(DeathCause.Body, s.Id);
                return;
            }
            if (State == FrogState.Growing && FX + P.BootHalfW > x0 && FX - P.BootHalfW < x1)
            {
                Die(DeathCause.Boots, s.Id);
                return;
            }
        }
    }

    void Die(DeathCause cause, int id)
    {
        DiedIn = State;
        State = FrogState.Dead;
        Cause = cause;
        KillerId = id;
        Events.Add(new SimEvent(SimEventKind.Death, (int)cause, id, FX));
    }

    // 今の高さで離したときの軌跡を、かたつむりを無視して先読みする (表示用)。
    public void PredictPath(List<float> outXY, int maxPoints)
    {
        outXY.Clear();
        float x = FX;
        float y = FY;
        float vx = Facing * LaunchVx(Boot);
        float vy = P.Vy0;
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
