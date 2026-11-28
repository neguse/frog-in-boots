// 自動で遊ぶボット。Sim の 1 tick ごとに押しているかを返す。
// lub のゲーム (環境変数 TTH_BOT) と dotnet のボット実行 (bot/) の両方が使う。

using System;
using System.Collections.Generic;

public interface IBot
{
    bool Decide(Sim s);
}

public sealed class BotRng
{
    int state;

    public BotRng(int seed)
    {
        state = seed == 0 ? 0x2545F491 : seed;
    }

    public float Next()
    {
        state = state ^ (state << 13);
        state = state ^ ((state >> 17) & 0x7FFF);
        state = state ^ (state << 5);
        return (state & 0xffff) / 65536.0f;
    }

    // 平均 0、標準偏差およそ 1 の正規分布に近い値 (一様乱数 4 つの和)。
    public float Gauss()
    {
        float sum = Next() + Next() + Next() + Next();
        return (sum - 2.0f) * 1.732f;
    }

    public int NextInt()
    {
        Next();
        return state;
    }
}

public sealed class IdleBot : IBot
{
    public bool Decide(Sim s) => false;
}

public sealed class HoldBot : IBot
{
    public bool Decide(Sim s) => true;
}

// 押す tick と離す tick を一定の周期で繰り返す連打。
public sealed class MashBot : IBot
{
    int on;
    int period;

    public MashBot(int onTicks, int periodTicks)
    {
        on = onTicks;
        period = periodTicks;
    }

    public bool Decide(Sim s) => s.Tick % period < on;
}

// 地上に降りるたびに、決まった長さだけ押して離す。
public sealed class FixedBot : IBot
{
    int hold;
    int left;

    public FixedBot(int holdTicks)
    {
        hold = holdTicks;
    }

    public bool Decide(Sim s)
    {
        if (s.State == FrogState.Ground)
        {
            left = hold;
            return true;
        }
        if (s.State == FrogState.Growing && left > 0)
        {
            left = left - 1;
            return true;
        }
        return false;
    }
}

public sealed class PlannerOpts
{
    // かたつむりの残り時間を知らないとして、何通りの未来で計画を評価するか。0 なら全部知っている。
    public int Beliefs = 0;
    // 決めてから押し始めるまでの遅れ (tick)。
    public int Reaction = 0;
    // 離す時のずれの標準偏差 (tick)。
    public float ReleaseSigma = 0.0f;
    // 着地の後にもう一度跳べるかを調べるか。
    public bool LookAhead = true;
    public int HoldStep = 3;
    // 得点と、着地点からかたつむりまでの余裕の重み。
    public float PointsWeight = 1.0f;
    public float MarginWeight = 2.0f;
    public List<int> Waits = new List<int> { 0, 8, 16, 30 };
}

// 押し始めと長さの組を先読みで比べ、着地して得点が多く、着地後も生き延びられる組を選ぶ。
public sealed class PlannerBot : IBot
{
    PlannerOpts o;
    BotRng rng;
    int waitLeft;
    int holdLeft = -1;
    int pendingStart = -1;
    int pendingHold;

    public PlannerBot(PlannerOpts opts, int seed)
    {
        o = opts;
        rng = new BotRng(seed);
    }

    public bool Decide(Sim s)
    {
        if (s.State == FrogState.Growing)
        {
            if (holdLeft > 0)
            {
                holdLeft = holdLeft - 1;
                return true;
            }
            holdLeft = -1;
            return false;
        }
        if (s.State != FrogState.Ground)
            return false;
        if (pendingStart >= 0)
        {
            if (pendingStart > 0)
            {
                pendingStart = pendingStart - 1;
                return false;
            }
            pendingStart = -1;
            int noisy = pendingHold + (int)Math.Round(rng.Gauss() * o.ReleaseSigma);
            holdLeft = Math.Max(0, noisy) - 1;
            return true;
        }
        if (waitLeft > 0)
        {
            waitLeft = waitLeft - 1;
            return false;
        }
        Plan(s, out int wait, out int hold);
        if (wait > 0)
        {
            waitLeft = Math.Min(wait, 4) - 1;
            return false;
        }
        if (o.Reaction > 0)
        {
            pendingStart = o.Reaction - 1;
            pendingHold = hold;
            return false;
        }
        int h = hold + (int)Math.Round(rng.Gauss() * o.ReleaseSigma);
        holdLeft = Math.Max(0, h) - 1;
        return true;
    }

    // これより長く押すとトゲに届く。
    int MaxHold(Sim s) => (int)Math.Ceiling(s.SafeBoot / (s.P.GrowSpeed * Sim.Dt));

    void Plan(Sim s, out int bestWait, out int bestHold)
    {
        int samples = Math.Max(1, o.Beliefs);
        var worlds = new List<Sim>();
        for (int i = 0; i < samples; i++)
            worlds.Add(o.Beliefs > 0 ? Belief(s) : s.Clone());
        int maxHold = MaxHold(s);
        var waits = new List<int>();
        var holds = new List<int>();
        var values = new List<float>();
        var landed = new List<Sim?>();
        foreach (var w0 in o.Waits)
        {
            int w = w0 + o.Reaction;
            for (int h = 0; h <= maxHold; h += o.HoldStep)
            {
                float sum = 0.0f;
                Sim? first = null;
                for (int k = 0; k < worlds.Count; k++)
                {
                    var c = worlds[k].Clone();
                    float v = Rollout(c, w, h, o.PointsWeight, o.MarginWeight);
                    sum = sum + v;
                    if (k == 0 && v > -500.0f)
                        first = c;
                }
                waits.Add(w0);
                holds.Add(h);
                values.Add(sum / worlds.Count);
                landed.Add(first);
            }
        }
        // 価値の高い順に、着地の後にまだ跳べる組を探す。
        var keys = new List<float>();
        for (int i = 0; i < values.Count; i++)
            keys.Add(values[i] - waits[i] * 0.01f);
        var order = new List<int>();
        for (int i = 0; i < keys.Count; i++)
        {
            int at = order.Count;
            while (at > 0 && keys[order[at - 1]] < keys[i])
                at = at - 1;
            order.Insert(at, i);
        }
        bestWait = waits[order[0]];
        bestHold = holds[order[0]];
        if (!o.LookAhead)
            return;
        foreach (var i in order)
        {
            var c = landed[i];
            if (c == null || values[i] < -500.0f)
                break;
            if (CanContinue(c))
            {
                bestWait = waits[i];
                bestHold = holds[i];
                return;
            }
        }
    }

    // 決めた組を最後まで進め、得点と着地の余裕を返す。死んだら大きな負の値。
    static float Rollout(Sim c, int wait, int hold, float pointsWeight, float marginWeight)
    {
        int score0 = c.Score;
        for (int i = 0; i < wait; i++)
        {
            c.Step(false);
            if (c.Dead)
                return -1000.0f + i;
        }
        // 押す長さ 0 も、実際には 1 tick 押して離す。
        int ticks = Math.Max(1, hold);
        for (int i = 0; i < ticks; i++)
        {
            c.Step(true);
            if (c.Dead)
                return -1000.0f + wait + i;
        }
        for (int i = 0; i < 400; i++)
        {
            c.Step(false);
            if (c.Dead)
                return -1000.0f + wait + hold + i;
            if (c.State == FrogState.Ground)
                break;
        }
        return (c.Score - score0) * pointsWeight + Margin(c) * marginWeight;
    }

    // 着地点から、こちらへ来るかたつむりまでの距離 (最大 3)。
    static float Margin(Sim c)
    {
        float m = 3.0f;
        foreach (var sn in c.Snails)
        {
            float d = Math.Abs(sn.X - c.FX);
            if (d < m)
                m = d;
        }
        return m;
    }

    bool CanContinue(Sim landed)
    {
        int maxHold = MaxHold(landed);
        for (int w = 0; w <= 30; w += 15)
        {
            for (int h = 0; h <= maxHold; h += 6)
            {
                var c = landed.Clone();
                if (Rollout(c, w, h, 0.0f, 0.0f) > -500.0f)
                    return true;
            }
        }
        return false;
    }

    // かたつむりの残り時間と今後の乱数を知らないとして、見えている様子から未来を 1 つ作る。
    Sim Belief(Sim s)
    {
        var c = s.Clone();
        for (int i = 0; i < c.Snails.Count; i++)
        {
            var sn = c.Snails[i];
            var k = c.P.Kinds[sn.Kind];
            float full = sn.Moving ? k.Move : k.Stop;
            sn.Timer = full * rng.Next();
            c.Snails[i] = sn;
        }
        c.Rng = rng.NextInt();
        return c;
    }
}

public static class Bots
{
    public static IBot? Make(string name, int seed)
    {
        if (name == "idle")
            return new IdleBot();
        if (name == "hold")
            return new HoldBot();
        if (name == "mash")
            return new MashBot(2, 6);
        if (name == "tap")
            return new FixedBot(0);
        if (name == "fixed20")
            return new FixedBot(20);
        if (name == "fixed45")
            return new FixedBot(45);
        if (name == "strong")
            return new PlannerBot(new PlannerOpts(), seed);
        if (name == "safe")
            return new PlannerBot(new PlannerOpts { PointsWeight = 0.02f, MarginWeight = 4.0f }, seed);
        if (name == "human")
            return new PlannerBot(new PlannerOpts { Beliefs = 3, Reaction = 12, ReleaseSigma = 4.0f, HoldStep = 4, Waits = new List<int> { 0, 12, 24 } }, seed);
        return null;
    }

    public static List<string> Names()
    {
        return new List<string> { "idle", "hold", "mash", "tap", "fixed20", "fixed45", "strong", "safe", "human" };
    }
}
