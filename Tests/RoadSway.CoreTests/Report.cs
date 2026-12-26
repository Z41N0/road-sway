using RoadSway;

/// <summary>The difficulty report: numbers for tuning the game (not a pass/fail test).
/// Run: dotnet run -c Release --project Tests/RoadSway.CoreTests -- report</summary>
static partial class Program
{
    static void Report()
    {
        RoadReport();
        if (Environment.GetEnvironmentVariable("ROAD_ONLY") == null)
            SurvivalReport();
    }

    /// <summary>What the road asks of the player over a run, measured with a perfect driver:
    /// how fast rows of traffic arrive, how many are pairs, how often the player has to change
    /// lane and how long they can sit in one lane doing nothing.</summary>
    static void RoadReport()
    {
        const float bucket = 20;
        const int buckets = 12;
        const int seeds = 30;
        var alive = new double[buckets];
        var speed = new double[buckets];
        var rows = new int[buckets];
        var pairs = new int[buckets];
        var moves = new int[buckets];
        var longestIdle = new float[buckets];
        var idleTotal = new double[buckets];
        var idleCount = new int[buckets];
        var emptyLongest = new float[buckets];
        var emptyAll = new List<float>[buckets];
        for (int b = 0; b < buckets; b++)
            emptyAll[b] = new List<float>();
        for (int seed = 200; seed < 200 + seeds; seed++)
        {
            int lastPasses = 0;
            int lastMoves = 0;
            float lastPassTime = -10;
            float lastMoveTime = 0;
            var laneLastCar = new float[TrafficSimulation.LaneCount];
            var counted = new HashSet<int>();
            Drive(
                seed,
                bucket * buckets - .1f,
                0,
                .4f,
                .9f,
                (sim, dt) =>
                {
                    int b = Math.Min(buckets - 1, (int)(sim.Elapsed / bucket));
                    alive[b] += dt;
                    // How long each lane stays empty: time between one car and the next in it.
                    foreach (var c in sim.Cars)
                    {
                        if (!c.Active || c.Z > 0 || !counted.Add(c.Id))
                            continue;
                        float empty = sim.Elapsed - laneLastCar[c.Lane];
                        laneLastCar[c.Lane] = sim.Elapsed;
                        emptyAll[b].Add(empty);
                        emptyLongest[b] = Math.Max(emptyLongest[b], empty);
                    }
                    speed[b] += sim.PlayerSpeed * dt;
                    if (sim.Overtakes > lastPasses)
                    {
                        // Cars passed within a third of a second of each other are one row.
                        if (sim.Elapsed - lastPassTime > .33f)
                            rows[b]++;
                        else
                            pairs[b]++;
                        lastPassTime = sim.Elapsed;
                        lastPasses = sim.Overtakes;
                    }
                    if (sim.PlayerMoves > lastMoves)
                    {
                        float idle = sim.Elapsed - lastMoveTime;
                        longestIdle[b] = Math.Max(longestIdle[b], idle);
                        idleTotal[b] += idle;
                        idleCount[b]++;
                        moves[b] += sim.PlayerMoves - lastMoves;
                        lastMoves = sim.PlayerMoves;
                        lastMoveTime = sim.Elapsed;
                    }
                }
            );
        }
        Console.WriteLine("ROAD (perfect driver, " + seeds + " runs)");
        Console.WriteLine(
            "  time     speed  closing  row every  pairs  lane changes  wait between changes   a lane stays empty"
        );
        Console.WriteLine(
            "   (s)    (km/h)   (m/s)      (s)             per 10 s      mean / longest (s)    typical / 95% / longest (s)"
        );
        for (int b = 0; b < buckets; b++)
        {
            if (alive[b] < 1)
                continue;
            double kmh = speed[b] / alive[b];
            double perRow = rows[b] > 0 ? alive[b] / rows[b] : 0;
            Console.WriteLine(
                $"  {b * bucket, 3:F0}-{(b + 1) * bucket, -4:F0} {kmh, 5:F0}   {(kmh - Difficulty.TrafficSpeed) / 3.6, 5:F1}     {perRow, 5:F2}     {100.0 * pairs[b] / Math.Max(1, rows[b]), 3:F0}%      {moves[b] / alive[b] * 10, 5:F1}         {idleTotal[b] / Math.Max(1, idleCount[b]), 4:F1} / {longestIdle[b], 4:F1}         {Percentile(emptyAll[b], .5f), 4:F1} / {Percentile(emptyAll[b], .95f), 4:F1} / {emptyLongest[b], 4:F1}"
            );
        }
    }

    static float Percentile(List<float> values, float share)
    {
        if (values.Count == 0)
            return 0;
        values.Sort();
        return values[Math.Min(values.Count - 1, (int)(values.Count * share))];
    }

    /// <summary>How long players of different skill last (40 runs each), and what ends their runs.</summary>
    static void SurvivalReport()
    {
        // reaction (s) and how uneven it is, time to commit to a lane change (s), safety berth (m),
        // road read ahead (s)
        var skills = new (
            string name,
            float reaction,
            float spread,
            float change,
            float margin,
            float horizon
        )[]
        {
            ("beginner", .5f, .45f, .7f, 1.6f, 2.5f),
            ("average", .38f, .4f, .6f, 1.4f, 3f),
            ("good", .28f, .35f, .5f, 1.2f, 4f),
            ("expert", .2f, .3f, .45f, 1f, 5f),
        };
        Console.WriteLine("SURVIVAL (40 runs each, capped at 600 s)");
        Console.WriteLine("  player     25%   median   75%   best    ends");
        foreach (var skill in skills)
        {
            var times = new List<float>();
            var kinds = new Dictionary<string, int>();
            for (int seed = 400; seed < 440; seed++)
            {
                TrafficSimulation last = null;
                var r = Drive(
                    seed,
                    600,
                    skill.reaction,
                    skill.change,
                    skill.margin,
                    (sim, dt) => last = sim,
                    skill.horizon,
                    skill.spread
                );
                times.Add(r.Seconds);
                if (!r.Crashed || last == null || last.CrashSlot < 0)
                    continue;
                var c = last.Cars[last.CrashSlot];
                string kind =
                    c.State == CarState.Changing ? "cut in"
                    : last.PlayerChanging ? "hit while changing"
                    : "hit in lane";
                kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
            }
            times.Sort();
            string ends = string.Join(", ", kinds.Select(k => k.Value + " " + k.Key));
            Console.WriteLine(
                $"  {skill.name, -9} {times[10], 4:F0} s  {times[20], 4:F0} s  {times[30], 4:F0} s  {times[39], 4:F0} s   {ends}"
            );
        }
    }
}
