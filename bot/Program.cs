// ボットを多数の seed で走らせ、生存時間・得点・死に方を集計する。
//
//   dotnet run -c Release --project bot -- [--games 200] [--bots idle,hold,mash,...] [--cap 600]
//                                          [--set Name=Value ...] [--kind i:Speed=2.0 ...]
//   dotnet run -c Release --project bot -- --replay strong 5      ボットの 1 試行を、ゲームに渡す引数 replay の形で出す
//   dotnet run -c Release --project bot -- --runs <runs.txt>      人の記録を再生して集計する

namespace BotRunner;

// Sim.cs と Bots.cs は TinyC# の標準ライブラリ (TinySystem) を使う。この file では、名前空間の中に書いた using が先に効き、.NET のものを使う。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

sealed class RunResult
{
    public float Seconds;
    public int Score;
    public DeathCause Cause;
    public FrogState DiedIn;
    public bool Capped;
    public int Jumps;
    public int ScoringJumps;
    public int Crossed;
    public int MaxCombo;
    public int Stomps;
    public int[] LevelHist = new int[8];
    public float FirstScoreAt = -1;
    public List<int> Toggles = new List<int>();
}

static class Program
{
    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int games = 200;
        float cap = 600;
        string[] bots = Bots.Names().ToArray();
        var prm = new SimParams();
        string? replayBot = null;
        int replaySeed = 0;
        string? runsPath = null;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == "--games") games = int.Parse(args[++i]);
            else if (a == "--cap") cap = float.Parse(args[++i]);
            else if (a == "--bots") bots = args[++i].Split(',');
            else if (a == "--set") Set(prm, args[++i]);
            else if (a == "--kind") SetKind(prm, args[++i]);
            else if (a == "--replay") { replayBot = args[++i]; replaySeed = int.Parse(args[++i]); }
            else if (a == "--runs") runsPath = args[++i];
            else if (a == "--trace") { }
            else if (a == "--moments") { }
            else { Console.Error.WriteLine($"unknown arg {a}"); return 2; }
        }

        if (replayBot != null)
        {
            var r = Run(prm, replayBot, replaySeed, cap);
            if (args.Contains("--trace"))
                Trace(prm, replaySeed, r.Toggles, r.Seconds);
            if (args.Contains("--moments"))
                Moments(prm, replaySeed, r.Toggles);
            Console.WriteLine($"score={r.Score} seconds={r.Seconds:F1} cause={r.Cause} in={r.DiedIn}");
            Console.WriteLine($"replay={replaySeed};{string.Join(",", r.Toggles)}");
            return 0;
        }
        if (runsPath != null)
        {
            ReplayRuns(prm, runsPath);
            return 0;
        }

        Console.WriteLine($"games={games} cap={cap}s");
        Console.WriteLine(Header());
        foreach (var name in bots)
        {
            var results = new RunResult[games];
            _ = Parallel.For(0, games, g => { results[g] = Run(prm, name, 1000 + g * 7, cap); });
            Console.WriteLine(Row(name, results));
        }
        return 0;
    }

    static void Set(SimParams prm, string kv)
    {
        var parts = kv.Split('=');
        var f = typeof(SimParams).GetField(parts[0], BindingFlags.Public | BindingFlags.Instance)
            ?? throw new ArgumentException($"no param {parts[0]}");
        if (f.FieldType == typeof(int)) f.SetValue(prm, int.Parse(parts[1]));
        else f.SetValue(prm, float.Parse(parts[1]));
    }

    // i:Field=value で i 番目の色の値を変える (Speed, Move, Stop, Unlock, Weight)。
    static void SetKind(SimParams prm, string spec)
    {
        var colon = spec.Split(':');
        int i = int.Parse(colon[0]);
        var kv = colon[1].Split('=');
        var k = prm.Kinds[i];
        float v = float.Parse(kv[1]);
        k = kv[0] switch
        {
            "Speed" => k with { Speed = v },
            "Move" => k with { Move = v },
            "Stop" => k with { Stop = v },
            "Unlock" => k with { Unlock = v },
            "Weight" => k with { Weight = v },
            "Thorny" => k with { Thorny = v != 0 },
            _ => throw new ArgumentException(kv[0]),
        };
        prm.Kinds[i] = k;
    }

    static RunResult Run(SimParams prm, string botName, int seed, float cap)
    {
        var sim = Sim.Make(seed, prm);
        var bot = Bots.Make(botName, seed * 31 + 7) ?? throw new ArgumentException($"no bot {botName}");
        var r = new RunResult();
        int maxTicks = (int)(cap / Sim.Dt);
        bool last = false;
        while (!sim.Dead() && sim.Tick < maxTicks)
        {
            bool held = bot.Decide(sim);
            if (held != last)
            {
                r.Toggles.Add(sim.Tick + 1);
                last = held;
            }
            sim.Step(held);
            Collect(sim, r);
        }
        Finish(sim, r);
        return r;
    }

    static void Collect(Sim sim, RunResult r)
    {
        foreach (var e in sim.Events)
        {
            if (e.Kind == SimEventKind.Land && e.A > 0)
            {
                r.ScoringJumps++;
                r.Crossed += e.A;
                r.LevelHist[Math.Min(e.B, 7)]++;
                if (r.FirstScoreAt < 0) r.FirstScoreAt = sim.Time;
            }
        }
    }

    static void Finish(Sim sim, RunResult r)
    {
        r.Seconds = sim.Time;
        r.Score = sim.Score;
        r.Cause = sim.Cause;
        r.DiedIn = sim.DiedIn;
        r.Capped = !sim.Dead();
        r.Jumps = sim.Jumps;
        r.MaxCombo = sim.BestCombo;
        r.Stomps = sim.Stomps;
    }

    static string Header() =>
        "bot      | surv p25/med/p75 (s)  | score mean/med/p90     | pts/min | jumps/min | N/jump | stomp/min | levels(1..5)        | death: grnd/boot/air/spike/thorn | capped";

    static string Row(string name, RunResult[] rs)
    {
        var surv = rs.Select(r => r.Seconds).OrderBy(x => x).ToArray();
        var score = rs.Select(r => (float)r.Score).OrderBy(x => x).ToArray();
        float totalMin = rs.Sum(r => r.Seconds) / 60f;
        float ppm = rs.Sum(r => r.Score) / Math.Max(totalMin, 1e-6f);
        float jpm = rs.Sum(r => r.Jumps) / Math.Max(totalMin, 1e-6f);
        int sj = rs.Sum(r => r.ScoringJumps);
        float npj = sj > 0 ? rs.Sum(r => r.Crossed) / (float)sj : 0;
        var lv = new int[6];
        foreach (var r in rs) for (int i = 1; i <= 5; i++) lv[i] += r.LevelHist[i];
        int lvTotal = Math.Max(1, lv.Sum());
        string lvs = string.Join(" ", Enumerable.Range(1, 5).Select(i => $"{100 * lv[i] / lvTotal,2}%"));
        int dGround = rs.Count(r => !r.Capped && r.Cause == DeathCause.Body && r.DiedIn != FrogState.Air);
        int dBoots = rs.Count(r => !r.Capped && r.Cause == DeathCause.Boots);
        int dAir = rs.Count(r => !r.Capped && r.Cause == DeathCause.Body && r.DiedIn == FrogState.Air);
        int dSpikes = rs.Count(r => !r.Capped && r.Cause == DeathCause.Spikes);
        int dThorns = rs.Count(r => !r.Capped && r.Cause == DeathCause.Thorns);
        float spm = rs.Sum(r => r.Stomps) / Math.Max(totalMin, 1e-6f);
        int capped = rs.Count(r => r.Capped);
        return $"{name,-8} | {Q(surv, .25f),5:F1} {Q(surv, .5f),5:F1} {Q(surv, .75f),5:F1}      | {score.Average(),6:F0} {Q(score, .5f),6:F0} {Q(score, .9f),6:F0} | {ppm,7:F0} | {jpm,9:F1} | {npj,6:F2} | {spm,9:F1} | {lvs} | {dGround,4} {dBoots,4} {dAir,4} {dSpikes,5} {dThorns,5}  | {capped}";
    }

    // 最後の 4 秒の様子を 0.1 秒ごとに出す。
    static void Trace(SimParams prm, int seed, List<int> toggles, float seconds)
    {
        var sim = Sim.Make(seed, prm);
        int ti = 0;
        bool held = false;
        while (!sim.Dead() && sim.Tick < 60 * 3600)
        {
            while (ti < toggles.Count && toggles[ti] == sim.Tick + 1) { held = !held; ti++; }
            sim.Step(held);
            if (sim.Time > seconds - 4 && (sim.Tick % 6 == 0 || sim.Dead()))
            {
                var sn = string.Join(" ", sim.Snails.Select(s => $"#{s.Id}k{s.Kind}{(s.Moving ? (s.Dir > 0 ? ">" : "<") : "=")}{s.X:F2}"));
                Console.WriteLine($"t={sim.Time:F2} {sim.State,-7} held={(held ? 1 : 0)} f=({sim.FX:F2},{sim.FY:F2}) v=({sim.VX:F1},{sim.VY:F1}) face={sim.Facing} boot={sim.Boot:F2} | {sn}");
            }
            foreach (var e in sim.Events)
                if (e.Kind != SimEventKind.Halt && e.Kind != SimEventKind.Go && sim.Time > seconds - 4)
                    Console.WriteLine($"    event {e.Kind} {e.A} {e.B} {e.X:F2}");
        }
    }

    // 見せ場の tick を出す。ゲームの frame は、題名からの 1 frame と、踏むたびの 3 tick の止まりの分だけ後ろへずれる。
    static void Moments(SimParams prm, int seed, List<int> toggles)
    {
        var sim = Sim.Make(seed, prm);
        int ti = 0;
        bool held = false;
        int stomps = 0;
        while (!sim.Dead() && sim.Tick < 60 * 3600)
        {
            while (ti < toggles.Count && toggles[ti] == sim.Tick + 1) { held = !held; ti++; }
            sim.Step(held);
            int frame = sim.Tick + 1 + stomps * 3;
            foreach (var e in sim.Events)
            {
                if (e.Kind == SimEventKind.Stomp)
                {
                    stomps++;
                    if (sim.Crossed.Count >= 2)
                        Console.WriteLine($"frame={frame} stomp n={sim.Crossed.Count} snails={sim.Snails.Count}");
                }
                if (e.Kind == SimEventKind.Land && e.A >= 3)
                    Console.WriteLine($"frame={frame} land n={e.A} L={e.B} pts={(int)e.X}");
                if (e.Kind == SimEventKind.Launch && e.A >= 4 && sim.Snails.Count >= 3)
                    Console.WriteLine($"frame={frame} launch L={e.A} snails={sim.Snails.Count}");
                if (e.Kind == SimEventKind.Death)
                    Console.WriteLine($"frame={frame} death cause={e.A}");
            }
        }
    }

    static float Q(float[] sorted, float q)
    {
        if (sorted.Length == 0) return 0;
        int i = Math.Clamp((int)(q * (sorted.Length - 1)), 0, sorted.Length - 1);
        return sorted[i];
    }

    // runs.txt の各行 (seed, ticks, score, toggles) を再生し、記録と同じ結果になるかと、人の操作の特徴を出す。
    static void ReplayRuns(SimParams prm, string path)
    {
        var holds = new List<int>();
        var results = new List<RunResult>();
        int mismatch = 0;
        foreach (var line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var kv = line.Split(' ').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "");
            int seed = int.Parse(kv["seed"]);
            int score = int.Parse(kv["score"]);
            var toggles = kv["toggles"].Length == 0 ? new List<int>() : kv["toggles"].Split(',').Select(int.Parse).ToList();
            var sim = Sim.Make(seed, prm);
            var r = new RunResult();
            int ti = 0;
            bool held = false;
            int pressAt = -1;
            while (!sim.Dead() && sim.Tick < 60 * 3600)
            {
                while (ti < toggles.Count && toggles[ti] == sim.Tick + 1)
                {
                    held = !held;
                    ti++;
                    if (held) pressAt = sim.Tick + 1;
                    else if (pressAt >= 0) holds.Add(sim.Tick + 1 - pressAt);
                }
                sim.Step(held);
                Collect(sim, r);
            }
            Finish(sim, r);
            if (sim.Score != score) mismatch++;
            results.Add(r);
        }
        Console.WriteLine($"runs={results.Count} replay mismatches={mismatch}");
        Console.WriteLine(Header());
        Console.WriteLine(Row("human", results.ToArray()));
        holds.Sort();
        if (holds.Count > 0)
            Console.WriteLine($"hold ticks p10={holds[holds.Count / 10]} p50={holds[holds.Count / 2]} p90={holds[holds.Count * 9 / 10]} n={holds.Count}");
    }
}
