// 自動で遊ぶボット。Sim の 1 tick ごとに押しているかを返す。
// lub のゲーム (環境変数 TTH_BOT) と dotnet のボット実行 (bot/) の両方が使う。

interface IBot
{
    bool Decide(Sim s);
}

class BotRng
{
    public required int State;

    public static BotRng Make(int seed) =>
        new BotRng { State = seed == 0 ? 0x2545F491 : seed };

    public float Next()
    {
        State = State ^ (State << 13);
        State = State ^ ((State >> 17) & 0x7FFF);
        State = State ^ (State << 5);
        return (State & 0xffff) / 65536.0f;
    }

    // 平均 0、標準偏差およそ 1 の正規分布に近い値 (一様乱数 4 つの和)。
    public float Gauss()
    {
        float sum = Next() + Next() + Next() + Next();
        return (sum - 2.0f) * 1.732f;
    }

    public int NextInt()
    {
        _ = Next();
        return State;
    }
}

class IdleBot : IBot
{
    public bool Decide(Sim s) => false;
}

class HoldBot : IBot
{
    public bool Decide(Sim s) => true;
}

// 押す tick と離す tick を一定の周期で繰り返す連打。
class MashBot : IBot
{
    public required int On;
    public required int Period;

    public bool Decide(Sim s) => s.Tick % Period < On;
}

// 地上に降りるたびに、決まった長さだけ押して離す。
class FixedBot : IBot
{
    public required int Hold;
    int left = 0;

    public bool Decide(Sim s)
    {
        if (s.State == FrogState.Ground)
        {
            left = Hold;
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

class PlannerOpts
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
    public List<int> Waits = [0, 8, 16, 30];
}

// 押し始めと長さの組を先読みで比べ、着地して得点が多く、着地後も生き延びられる組を選ぶ。
class PlannerBot : IBot
{
    public required PlannerOpts O;
    public required BotRng Rng;
    int waitLeft = 0;
    int holdLeft = -1;
    int pendingStart = -1;
    int pendingHold = 0;

    public static PlannerBot Make(PlannerOpts opts, int seed) =>
        new PlannerBot { O = opts, Rng = BotRng.Make(seed) };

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
            int noisy = pendingHold + (int)Math.Round(Rng.Gauss() * O.ReleaseSigma);
            holdLeft = Math.Max(0, noisy) - 1;
            return true;
        }
        if (waitLeft > 0)
        {
            waitLeft = waitLeft - 1;
            return false;
        }
        var (wait, hold) = Plan(s);
        if (wait > 0)
        {
            waitLeft = Math.Min(wait, 4) - 1;
            return false;
        }
        if (O.Reaction > 0)
        {
            pendingStart = O.Reaction - 1;
            pendingHold = hold;
            return false;
        }
        int h = hold + (int)Math.Round(Rng.Gauss() * O.ReleaseSigma);
        holdLeft = Math.Max(0, h) - 1;
        return true;
    }

    // これより長く押すとトゲに届く。
    int MaxHold(Sim s) => (int)Math.Ceiling(s.SafeBoot() / (s.P.GrowSpeed * Sim.Dt));

    (int BestWait, int BestHold) Plan(Sim s)
    {
        int samples = Math.Max(1, O.Beliefs);
        List<Sim> worlds = [];
        for (int i = 0; i < samples; i++)
            worlds.Add(O.Beliefs > 0 ? Belief(s) : s.Clone());
        int maxHold = MaxHold(s);
        List<int> waits = [];
        List<int> holds = [];
        List<float> values = [];
        List<Sim?> landed = [];
        foreach (var w0 in O.Waits)
        {
            int w = w0 + O.Reaction;
            for (int h = 0; h <= maxHold; h += O.HoldStep)
            {
                float sum = 0.0f;
                Sim? first = null;
                for (int k = 0; k < worlds.Count; k++)
                {
                    var c = worlds[k].Clone();
                    float v = Rollout(c, w, h, O.PointsWeight, O.MarginWeight);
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
        List<float> keys = [];
        for (int i = 0; i < values.Count; i++)
            keys.Add(values[i] - waits[i] * 0.01f);
        List<int> order = [];
        for (int i = 0; i < keys.Count; i++)
        {
            int at = order.Count;
            while (at > 0 && keys[order[at - 1]] < keys[i])
                at = at - 1;
            order.Insert(at, i);
        }
        var bestWait = waits[order[0]];
        var bestHold = holds[order[0]];
        if (!O.LookAhead)
            return (bestWait, bestHold);
        foreach (var i in order)
        {
            if (landed[i] is not { } c || values[i] < -500.0f)
                break;
            if (CanContinue(c))
            {
                bestWait = waits[i];
                bestHold = holds[i];
                return (bestWait, bestHold);
            }
        }
        return (bestWait, bestHold);
    }

    // 決めた組を最後まで進め、得点と着地の余裕を返す。死んだら大きな負の値。
    static float Rollout(Sim c, int wait, int hold, float pointsWeight, float marginWeight)
    {
        int score0 = c.Score;
        for (int i = 0; i < wait; i++)
        {
            c.Step(false);
            if (c.Dead())
                return -1000.0f + i;
        }
        // 押す長さ 0 も、実際には 1 tick 押して離す。
        int ticks = Math.Max(1, hold);
        for (int i = 0; i < ticks; i++)
        {
            c.Step(true);
            if (c.Dead())
                return -1000.0f + wait + i;
        }
        for (int i = 0; i < 400; i++)
        {
            c.Step(false);
            if (c.Dead())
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
            sn = sn with { Timer = full * Rng.Next() };
            c.Snails[i] = sn;
        }
        c.Rng = Rng.NextInt();
        return c;
    }
}

static class Bots
{
    public static IBot? Make(string name, int seed)
    {
        if (name == "idle")
            return new IdleBot { };
        if (name == "hold")
            return new HoldBot { };
        if (name == "mash")
            return new MashBot { On = 2, Period = 6 };
        if (name == "tap")
            return new FixedBot { Hold = 0 };
        if (name == "fixed20")
            return new FixedBot { Hold = 20 };
        if (name == "fixed45")
            return new FixedBot { Hold = 45 };
        if (name == "strong")
            return PlannerBot.Make(new PlannerOpts { }, seed);
        if (name == "safe")
            return PlannerBot.Make(new PlannerOpts { PointsWeight = 0.02f, MarginWeight = 4.0f }, seed);
        if (name == "human")
            return PlannerBot.Make(new PlannerOpts { Beliefs = 3, Reaction = 12, ReleaseSigma = 4.0f, HoldStep = 4, Waits = [0, 12, 24] }, seed);
        return null;
    }

    public static List<string> Names()
    {
        return ["idle", "hold", "mash", "tap", "fixed20", "fixed45", "strong", "safe", "human"];
    }
}
