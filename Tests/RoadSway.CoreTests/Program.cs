using RoadSway;

static partial class Program
{
    static int passed;
    static int failed;
    static string filter;
    static bool skipLong;

    static void Check(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    static void Test(string name, Action action)
    {
        if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
            return;
        if (skipLong && name.StartsWith("long:"))
            return;
        try
        {
            action();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine("FAIL " + name + ": " + e.Message);
        }
    }

    /// <summary>The live fleet: seven car models and three heavy vehicles, as in the game (48 slots).
    /// Sizes are the same as SIZES in Tools/make_cars.py and FleetSize in HighwayWorld.Cars.cs.</summary>
    static CarFootprint[] Fleet()
    {
        var models = new[]
        {
            new CarFootprint(1.9f, 4.6f, false, 0),
            new CarFootprint(2.0f, 4.7f, false, 1),
            new CarFootprint(1.86f, 3.95f, false, 2),
            new CarFootprint(2.04f, 5.3f, false, 3),
            new CarFootprint(1.9f, 4.6f, false, 4),
            new CarFootprint(2.4f, 6.6f, true, 5),
            new CarFootprint(2.6f, 13.0f, true, 6),
            new CarFootprint(1.96f, 4.9f, false, 7),
            new CarFootprint(2.54f, 11.0f, true, 8),
            new CarFootprint(1.88f, 4.35f, false, 9),
        };
        var slots = new CarFootprint[48];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = models[i % models.Length];
        return slots;
    }

    static TrafficSimulation Road(int seed, bool traffic = true)
    {
        var sim = new TrafficSimulation();
        sim.Configure(Fleet());
        sim.Start(seed);
        sim.AutoTraffic = traffic;
        if (traffic)
            sim.Populate(7);
        return sim;
    }

    static TrafficSimulation EmptyRoad(float speed = 150)
    {
        var sim = new TrafficSimulation { FixedHeroSpeed = speed, AutoTraffic = false };
        sim.Configure(Fleet());
        sim.Start(1);
        return sim;
    }

    sealed class RunResult
    {
        public float Seconds;
        public float TopSpeed;
        public long Score;
        public int NearMisses;
        public int LaneChanges;
        public int GuardFixes;
        public int GuardFailures;
        public int NoWay;
        public int Spawns;
        public bool Crashed;
        public float MeanAhead;
    }

    static RunResult Drive(
        int seed,
        float seconds,
        float reaction,
        float laneChangeTime,
        float margin,
        Action<TrafficSimulation, float> watch = null,
        float horizon = 0,
        float spread = 0
    )
    {
        var sim = Road(seed);
        var bot = new Autopilot
        {
            Reaction = reaction,
            ReactionSpread = spread,
            Seed = seed,
        };
        bot.Reset();
        bot.Planner.LaneChangeTime = laneChangeTime;
        bot.Planner.Margin = margin;
        if (horizon > 0)
        {
            bot.Planner.Horizon = horizon;
            bot.Cautious.Horizon = horizon;
            bot.Cautious.LaneChangeTime = Math.Max(
                bot.Cautious.LaneChangeTime,
                laneChangeTime + .1f
            );
        }
        const float dt = 1f / 60;
        double ahead = 0;
        int samples = 0;
        while (sim.Running && sim.Elapsed < seconds)
        {
            bot.Act(sim, dt);
            sim.Step(dt);
            watch?.Invoke(sim, dt);
            int count = 0;
            foreach (var c in sim.Cars)
                if (c.Active && c.Z > 0 && c.Z < 300)
                    count++;
            ahead += count;
            samples++;
        }
        return new RunResult
        {
            Seconds = sim.Elapsed,
            TopSpeed = sim.TopSpeed,
            Score = sim.Score,
            NearMisses = sim.NearMisses,
            LaneChanges = sim.LaneChanges,
            GuardFixes = sim.GuardFixes,
            GuardFailures = sim.GuardFailures,
            NoWay = bot.NoWayMoments,
            Crashed = sim.Crashed,
            Spawns = sim.Spawns,
            MeanAhead = (float)(ahead / Math.Max(1, samples)),
        };
    }

    /// <summary>Moves the phone from one angle to another over <paramref name="seconds"/> at 60 Hz; returns the final lane.</summary>
    static int Sweep(TiltSteering tilt, float from, float to, float seconds, List<int> zones = null)
    {
        int frames = Math.Max(1, (int)Math.Round(seconds * 60));
        int zone = tilt.Zone;
        for (int i = 1; i <= frames; i++)
        {
            zone = tilt.Step(from + (to - from) * i / frames, 1f / 60);
            if (zones != null && (zones.Count == 0 || zones[zones.Count - 1] != zone))
                zones.Add(zone);
        }
        return zone;
    }

    static int Hold(TiltSteering tilt, float angle, float seconds, List<int> zones = null)
    {
        int zone = tilt.Zone;
        for (float t = 0; t < seconds; t += 1f / 60)
        {
            zone = tilt.Step(angle, 1f / 60);
            if (zones != null && (zones.Count == 0 || zones[zones.Count - 1] != zone))
                zones.Add(zone);
        }
        return zone;
    }

    static int Main(string[] args)
    {
        // ROAD_TUNE="ComfortEnd=.8;RowTimeEnd=1.1" overrides Difficulty tuning for experiments.
        foreach (
            var item in (Environment.GetEnvironmentVariable("ROAD_TUNE") ?? "").Split(
                ';',
                StringSplitOptions.RemoveEmptyEntries
            )
        )
        {
            var kv = item.Split('=');
            var field = typeof(Difficulty).GetField(kv[0].Trim());
            if (field == null)
            {
                Console.WriteLine("Unknown tuning field " + kv[0]);
                continue;
            }
            field.SetValue(
                null,
                float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture)
            );
            Console.WriteLine($"  tuning {kv[0]} = {kv[1]}");
        }
        if (args.Length > 0 && args[0] == "report")
        {
            Report();
            return 0;
        }
        filter = args.Length > 0 && args[0] != "all" && !args[0].StartsWith("--") ? args[0] : null;
        skipLong = args.Contains("--skip-long");

        Test(
            "a lane change moves exactly one lane in about a third of a second",
            () =>
            {
                var sim = EmptyRoad();
                Check(
                    sim.RequestLaneChange(1) && sim.PlayerLane == 2 && sim.PlayerChanging,
                    "Lane change was not accepted"
                );
                float done = -1;
                float previous = 0;
                bool monotonic = true;
                for (int i = 0; i < 120; i++)
                {
                    sim.Step(1f / 120);
                    if (
                        sim.PlayerX < previous - 1e-5f
                        || sim.PlayerX > TrafficSimulation.LaneWidth + 1e-4f
                    )
                        monotonic = false;
                    previous = sim.PlayerX;
                    if (done < 0 && !sim.PlayerChanging)
                        done = (i + 1) / 120f;
                }
                Check(done > .25f && done < .4f, "One lane took " + done + " s");
                Check(
                    monotonic && Math.Abs(sim.PlayerX - TrafficSimulation.LaneWidth) < 1e-4f,
                    "The car did not glide straight into the next lane centre"
                );
                Check(
                    !sim.RequestLaneChange(1)
                        && sim.LastHeroMove == PlayerMove.Edge
                        && sim.PlayerLane == 2,
                    "The car changed lanes past the road edge"
                );
                Console.WriteLine($"  one lane in {done:F2} s");
            }
        );
        Test(
            "a second tilt during a change carries on; an occupied lane is refused",
            () =>
            {
                var sim = EmptyRoad();
                sim.RequestLaneChange(-1);
                sim.Step(.1f);
                Check(
                    sim.RequestLaneChange(1) && sim.LastHeroMove == PlayerMove.Queued,
                    "A tilt during a lane change was not held"
                );
                sim.Step(1);
                Check(
                    sim.PlayerLane == 1 && Math.Abs(sim.PlayerX) < 1e-4f && sim.PlayerMoves == 2,
                    "The held tilt did not run after the first change"
                );
                // A car right beside the player (same speed) in the right lane.
                sim = EmptyRoad();
                sim.Place(0, 2, 1, 150);
                int refused = 0;
                sim.PlayerMoveRefused = d => refused++;
                Check(
                    !sim.RequestLaneChange(1)
                        && sim.LastHeroMove == PlayerMove.Occupied
                        && sim.PlayerLane == 1,
                    "Changing into a car alongside was allowed"
                );
                sim.Step(1);
                Check(
                    sim.Running && sim.PlayerLane == 1 && sim.PlayerX == 0,
                    "A refused change still moved the car"
                );
                // The same car a moment from clearing: the request waits briefly, then goes.
                sim = EmptyRoad();
                sim.Place(0, 2, -4.2f, 100);
                Check(sim.RequestLaneChange(1), "A lane about to clear was refused outright");
                sim.Step(1);
                Check(sim.Running && sim.PlayerLane == 2, "The waiting lane change never ran");
                // A car in the player's own lane does not stop the escape.
                sim = EmptyRoad();
                sim.Place(0, 1, 16, 60);
                Check(
                    sim.RequestLaneChange(-1),
                    "Escaping a car ahead in the player's lane was refused"
                );
                sim.Step(2);
                Check(sim.Running, "The escape crashed");
            }
        );
        Test(
            "tilt: the car goes where the phone points",
            () =>
            {
                var tilt = new TiltSteering { SideAngle = 10, CentreAngle = 5 };
                tilt.Reset(0);
                Check(
                    Sweep(tilt, 0, -15, .15f) == -1 && Hold(tilt, -15, 2) == -1,
                    "Tilting left did not hold the left lane"
                );
                Check(
                    Sweep(tilt, -15, 0, .2f) == 0,
                    "Levelling the phone did not bring the car back to the middle"
                );
                Check(Sweep(tilt, 0, 14, .15f) == 1, "Tilting right did not reach the right lane");
                // One sweep from the left all the way to the right ends in the right lane.
                Sweep(tilt, 14, -14, .4f);
                Hold(tilt, -14, .3f);
                var seen = new List<int>();
                Sweep(tilt, -14, 14, .3f, seen);
                Hold(tilt, 14, .2f, seen);
                Check(
                    seen.Count > 0 && seen[seen.Count - 1] == 1 && seen.Contains(0),
                    "A left-to-right sweep gave [" + string.Join(",", seen) + "]"
                );
            }
        );
        Test(
            "tilt: level is the real horizontal, so starting tilted means a side lane",
            () =>
            {
                var tilt = new TiltSteering { SideAngle = 10, CentreAngle = 5 };
                tilt.Reset(15);
                Check(tilt.Zone == 1, "A run started tilted right was not in the right lane");
                Check(Hold(tilt, 15, 5) == 1, "Holding the right tilt left the right lane");
                Check(
                    Sweep(tilt, 15, 0, .2f) == 0 && Hold(tilt, 0, .2f) == 0,
                    "Levelling the phone did not bring the car to the middle"
                );
                tilt.Reset(-14);
                Check(tilt.Zone == -1, "A run started tilted left was not in the left lane");
                tilt.Reset(3);
                Check(tilt.Zone == 0, "A run started nearly level was not in the middle lane");
                Check(Hold(tilt, 3, 30) == 0, "A slight hold left the middle lane");
            }
        );
        Test(
            "tilt: hand shake never leaves the middle",
            () =>
            {
                var tilt = new TiltSteering { SideAngle = 10, CentreAngle = 5 };
                tilt.Reset(0);
                var rng = new Random(3);
                int changes = 0;
                int last = 0;
                for (float t = 0; t < 20; t += 1f / 60)
                {
                    float hold = 4 * (float)Math.Sin(t * .3f);
                    float shake = (float)(Math.Sin(t * 47) * 3 + (rng.NextDouble() * 2 - 1) * 2.5);
                    int zone = tilt.Step(hold + shake, 1f / 60);
                    if (zone != last)
                    {
                        changes++;
                        last = zone;
                    }
                }
                Check(changes == 0, changes + " lane changes from shaking");
            }
        );
        Test(
            "tilt: near the threshold it does not flicker; a held side lane stays",
            () =>
            {
                var tilt = new TiltSteering { SideAngle = 10, CentreAngle = 5 };
                tilt.Reset(0);
                Sweep(tilt, 0, 11, .15f);
                var rng = new Random(5);
                int changes = 0;
                int last = tilt.Zone;
                for (float t = 0; t < 6; t += 1f / 60)
                {
                    int zone = tilt.Step(9 + (float)rng.NextDouble() * 3 - 1.5f, 1f / 60);
                    if (zone != last)
                    {
                        changes++;
                        last = zone;
                    }
                }
                Check(
                    changes == 0,
                    "Hovering just under the side angle flickered " + changes + " times"
                );
                Check(
                    Hold(tilt, -16, 30) == -1,
                    "A left lane held for 30 s drifted back to the middle"
                );
            }
        );
        Test(
            "player speed climbs continuously from 120 km/h",
            () =>
            {
                float previous = 0;
                foreach (float t in new[] { 0f, 10, 30, 60, 120, 180, 300, 900 })
                {
                    float speed = Difficulty.PlayerSpeed(t);
                    Check(speed >= previous, "Speed fell at " + t + " s");
                    Check(speed <= Difficulty.TopSpeed, "Speed beyond the top speed");
                    previous = speed;
                }
                Check(
                    Math.Abs(Difficulty.PlayerSpeed(0) - 120) < .01f,
                    "Run did not start at 120 km/h"
                );
                Check(
                    Difficulty.PlayerSpeed(60) > 190 && Difficulty.PlayerSpeed(180) > 255,
                    "Speed builds too slowly"
                );
                Console.WriteLine(
                    $"  30 s {Difficulty.PlayerSpeed(30):F0}, 60 s {Difficulty.PlayerSpeed(60):F0}, 120 s {Difficulty.PlayerSpeed(120):F0}, 180 s {Difficulty.PlayerSpeed(180):F0} km/h"
                );
            }
        );
        Test(
            "driving into a car crashes, passing beside it does not",
            () =>
            {
                var sim = EmptyRoad();
                sim.Place(0, 1, 40, 60);
                bool crashed = false;
                sim.Crash = () => crashed = true;
                sim.Step(3);
                Check(crashed && sim.Crashed && !sim.Running, "Rear-end contact was not a crash");
                sim = EmptyRoad();
                sim.Place(0, 2, 40, 60);
                sim.Step(3);
                Check(
                    sim.Running && sim.Overtakes == 1,
                    "Passing a car in the next lane crashed or was not counted"
                );
            }
        );
        Test(
            "close passes score near misses and chain combos",
            () =>
            {
                var sim = EmptyRoad();
                var events = new List<NearMissEvent>();
                sim.NearMiss = e => events.Add(e);
                // Hug the right edge of the centre lane: ~0.5 m from a car in the right lane.
                sim.PlayerX = 1.2f;
                sim.Place(0, 2, 30, 60);
                sim.Place(1, 2, 60, 60);
                sim.Place(2, 2, 90, 60);
                sim.Step(4);
                Check(sim.Running, "Close pass crashed");
                Check(
                    events.Count == 3 && events[2].Combo == 3,
                    "Expected a 3x combo, got " + events.Count + " near misses"
                );
                Check(
                    events[2].Points > events[0].Points && sim.BestCombo == 3,
                    "Combo did not raise the reward"
                );
                sim.Step(TrafficSimulation.ComboWindow + .2f);
                Check(sim.Combo == 0, "Combo did not expire");
                var wide = EmptyRoad();
                int wideEvents = 0;
                wide.NearMiss = e => wideEvents++;
                wide.Place(0, 2, 30, 60);
                wide.Step(3);
                Check(wideEvents == 0, "A lane-centred pass counted as a near miss");
            }
        );
        Test(
            "score grows with distance and faster driving pays more",
            () =>
            {
                var slow = EmptyRoad(150);
                slow.Step(10);
                var fast = EmptyRoad(250);
                fast.Step(10);
                Check(
                    slow.Score > 0 && fast.Score > slow.Score * 2,
                    $"Score 150 km/h {slow.Score}, 250 km/h {fast.Score}"
                );
            }
        );
        Test(
            "planner sees walls and gaps",
            () =>
            {
                var sim = EmptyRoad(150);
                sim.Place(0, 0, 60, 60);
                sim.Place(1, 1, 60, 60);
                sim.Place(2, 2, 60, 60);
                var planner = new RoutePlanner();
                Check(!planner.Passable(sim), "A three-lane wall was passable");
                sim = EmptyRoad(150);
                sim.Place(0, 0, 60, 60);
                sim.Place(1, 1, 60, 60);
                Check(planner.Passable(sim), "An open lane was not found");
                // Driving on, the autopilot ends up in the open lane without touching anything.
                var bot = new Autopilot();
                for (int i = 0; i < 240 && sim.Running; i++)
                {
                    bot.Act(sim, 1f / 60);
                    sim.Step(1f / 60);
                }
                Check(
                    sim.Running && TrafficSimulation.NearestLane(sim.PlayerX) == 2,
                    "Autopilot did not take the open lane"
                );
            }
        );
        Test(
            "traffic drives on its own: signals, then changes lanes",
            () =>
            {
                var signalStart = new Dictionary<int, float>();
                int changes = 0;
                int unsignalled = 0;
                var state = new Dictionary<int, CarState>();
                var result = Drive(
                    11,
                    150,
                    0,
                    .4f,
                    .9f,
                    (sim, dt) =>
                    {
                        foreach (var c in sim.Cars)
                        {
                            if (!c.Active)
                            {
                                state.Remove(c.Slot);
                                continue;
                            }
                            state.TryGetValue(c.Slot, out var before);
                            if (c.State == CarState.Signaling && before != CarState.Signaling)
                                signalStart[c.Id] = sim.Elapsed;
                            if (c.State == CarState.Changing && before != CarState.Changing)
                            {
                                changes++;
                                if (
                                    !signalStart.TryGetValue(c.Id, out float s)
                                    || sim.Elapsed - s < .5f
                                )
                                    unsignalled++;
                            }
                            state[c.Slot] = c.State;
                        }
                    }
                );
                // Drivers mostly keep their lane: a handful of changes in 150 s, not none.
                Check(
                    changes >= 6,
                    "Only " + changes + " traffic lane changes in " + result.Seconds + " s"
                );
                Check(unsignalled == 0, unsignalled + " lane changes without a visible signal");
                Console.WriteLine($"  {changes} lane changes in {result.Seconds:F0} s");
            }
        );
        Test(
            "traffic never changes lanes when the player is close",
            () =>
            {
                int changes = 0;
                int tooClose = 0;
                float closest = float.MaxValue;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var state = new Dictionary<int, CarState>();
                    Drive(
                        seed,
                        120,
                        0,
                        .4f,
                        .9f,
                        (sim, dt) =>
                        {
                            foreach (var c in sim.Cars)
                            {
                                if (!c.Active)
                                {
                                    state.Remove(c.Slot);
                                    continue;
                                }
                                state.TryGetValue(c.Slot, out var before);
                                if (c.State == CarState.Changing && before != CarState.Changing)
                                {
                                    changes++;
                                    if (c.Z >= -8)
                                    {
                                        float closing = (sim.PlayerSpeed - c.Speed) / 3.6f;
                                        float arrive = closing > .5f ? c.Z / closing : 99;
                                        float spare = arrive - c.ChangeDuration;
                                        closest = Math.Min(closest, spare);
                                        if (
                                            c.Z < Difficulty.TurnClearDistance - .5f
                                            || spare < Difficulty.TurnClearTime - .05f
                                        )
                                            tooClose++;
                                    }
                                }
                                state[c.Slot] = c.State;
                            }
                        }
                    );
                }
                Check(changes > 20, "Only " + changes + " traffic lane changes");
                Check(
                    tooClose == 0,
                    tooClose + " of " + changes + " lane changes started near the player"
                );
                Console.WriteLine(
                    $"  {changes} lane changes, closest finished {closest:F2} s before the player arrived"
                );
            }
        );
        Test(
            "cars that look the same are not spawned near each other",
            () =>
            {
                int spawns = 0;
                int twins = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var seen = new HashSet<int>();
                    Drive(
                        seed,
                        120,
                        0,
                        .4f,
                        .9f,
                        (sim, dt) =>
                        {
                            foreach (var c in sim.Cars)
                            {
                                if (!c.Active || !seen.Add(c.Id))
                                    continue;
                                spawns++;
                                foreach (var o in sim.Cars)
                                    if (
                                        o != c
                                        && o.Active
                                        && o.Look == c.Look
                                        && Math.Abs(o.Z - c.Z) < 40
                                    )
                                    {
                                        twins++;
                                        break;
                                    }
                            }
                        }
                    );
                }
                Check(spawns > 200, "Only " + spawns + " cars arrived");
                Check(twins == 0, twins + " of " + spawns + " cars arrived next to a twin");
                Console.WriteLine($"  {spawns} arrivals, {twins} next to a same-looking car");
            }
        );
        Test(
            "traffic never drives through other traffic",
            () =>
            {
                int overlaps = 0;
                for (int seed = 1; seed <= 8; seed++)
                    Drive(
                        seed,
                        180,
                        0,
                        .4f,
                        .9f,
                        (sim, dt) =>
                        {
                            for (int a = 0; a < sim.Cars.Count; a++)
                            {
                                var p = sim.Cars[a];
                                if (!p.Active)
                                    continue;
                                for (int b = a + 1; b < sim.Cars.Count; b++)
                                {
                                    var q = sim.Cars[b];
                                    if (!q.Active)
                                        continue;
                                    if (
                                        Math.Abs(p.X - q.X) < (p.Width + q.Width) * .5f - .1f
                                        && Math.Abs(p.Z - q.Z) < (p.Length + q.Length) * .5f - .1f
                                    )
                                        overlaps++;
                                }
                            }
                        }
                    );
                Check(overlaps == 0, overlaps + " frames with overlapping traffic");
            }
        );
        Test(
            "traffic flows steadily and you meet it more often as the run goes on",
            () =>
            {
                // Cars passed per 10 s, in 10 s windows, for the first seed the perfect driver survives 200 s.
                List<int> windows = null;
                for (int seed = 5; seed < 25 && (windows == null || windows.Count < 20); seed++)
                {
                    windows = new List<int>();
                    int passed = 0;
                    float mark = 10;
                    Drive(
                        seed,
                        200,
                        0,
                        .4f,
                        .9f,
                        (sim, dt) =>
                        {
                            if (sim.Elapsed >= mark)
                            {
                                windows.Add(sim.Overtakes - passed);
                                passed = sim.Overtakes;
                                mark += 10;
                            }
                        }
                    );
                }
                Check(windows.Count >= 20, "No seed survived 200 s");
                float early = (windows[0] + windows[1]) / 2f;
                float late = (windows[17] + windows[18] + windows[19]) / 3f;
                // Steady: no 10 s stretch after the opening is empty or a sudden pile-up.
                int quiet = 0;
                for (int i = 2; i < windows.Count; i++)
                    if (windows[i] < early * .5f)
                        quiet++;
                Console.WriteLine($"  cars passed per 10 s: {string.Join(" ", windows)}");
                Check(late > early * 1.6f, $"Encounters early {early:F1}, late {late:F1} per 10 s");
                Check(quiet == 0, quiet + " near-empty 10 s stretches");
            }
        );
        Test(
            "gaps between lanes are side by side or comfortable to switch through",
            () =>
            {
                int pairs = 0;
                int awkward = 0;
                float worst = float.PositiveInfinity;
                for (int seed = 30; seed < 36; seed++)
                    Drive(
                        seed,
                        150,
                        0,
                        .4f,
                        .9f,
                        (sim, dt) =>
                        {
                            for (int i = 0; i < sim.Cars.Count; i++)
                            {
                                var a = sim.Cars[i];
                                if (
                                    !a.Active
                                    || a.Z < 5
                                    || a.Z > 90
                                    || a.State != CarState.Cruising
                                )
                                    continue;
                                for (int j = 0; j < sim.Cars.Count; j++)
                                {
                                    var b = sim.Cars[j];
                                    if (
                                        j == i
                                        || !b.Active
                                        || b.Z <= a.Z
                                        || b.Lane == a.Lane
                                        || b.State != CarState.Cruising
                                    )
                                        continue;
                                    float gap = b.Z - a.Z - (a.Length + b.Length) * .5f;
                                    if (gap > 120)
                                        continue;
                                    pairs++;
                                    float comfort = sim.ComfortGapAt(a.Z);
                                    if (
                                        gap > TrafficSimulation.SideBySide + 1
                                        && gap < comfort * .75f
                                    )
                                    {
                                        awkward++;
                                        worst = Math.Min(worst, gap / comfort);
                                    }
                                }
                            }
                        }
                    );
                float share = awkward / (float)Math.Max(1, pairs);
                Console.WriteLine(
                    $"  {pairs} cross-lane spacings met, {share:P1} awkward (worst {worst:F2} of a comfort gap)"
                );
                Check(share < .03f, $"{share:P1} of cross-lane spacings were awkwardly narrow");
            }
        );
        Test(
            "same seed and inputs replay identically",
            () =>
            {
                var a = Drive(77, 60, 0, .4f, .9f);
                var b = Drive(77, 60, 0, .4f, .9f);
                Check(
                    a.Score == b.Score && a.Seconds == b.Seconds && a.LaneChanges == b.LaneChanges,
                    "Replays diverged"
                );
            }
        );
        Test(
            "long: a perfect driver is not trapped early (no impossible walls)",
            () =>
            {
                int seeds = skipLong ? 8 : 60;
                int crashes = 0;
                int fixes = 0;
                int failures = 0;
                int noWay = 0;
                float minutes = 0;
                float earliest = float.PositiveInfinity;
                for (int seed = 100; seed < 100 + seeds; seed++)
                {
                    var r = Drive(seed, 300, 0, .4f, .9f);
                    minutes += r.Seconds / 60;
                    fixes += r.GuardFixes;
                    failures += r.GuardFailures;
                    noWay += r.NoWay;
                    if (r.Crashed)
                    {
                        crashes++;
                        earliest = Math.Min(earliest, r.Seconds);
                        Console.WriteLine(
                            $"  seed {seed}: crashed at {r.Seconds:F1} s, {r.TopSpeed:F0} km/h"
                        );
                    }
                }
                Console.WriteLine(
                    $"  {crashes} crashes in {minutes:F0} min; guard fixes {fixes}, guard failures {failures}, no-way moments {noWay}, earliest {earliest:F0} s"
                );
                // Late in a run (250+ km/h, full density) even a perfect driver is caught out now and
                // then. Early traps are rare (a slow pack can box the player in) but never instant.
                Check(earliest >= 30, "A perfect driver was trapped after only " + earliest + " s");
                Check(
                    crashes <= minutes / 8,
                    crashes + " crashes in " + minutes + " min for a perfect driver"
                );
            }
        );
        Test(
            "long: a human-like player is challenged (difficulty report)",
            () =>
            {
                var times = new List<float>();
                long best = 0;
                for (int seed = 400; seed < 440; seed++)
                {
                    // An average player (the same model as in the difficulty report): about 0.4 s
                    // from seeing to tilting (sometimes slower), a lane change that takes 0.6 s to
                    // commit to, a wide safety berth, and only ~3 s of road read ahead.
                    var r = Drive(seed, 600, .38f, .6f, 1.4f, null, 3f, .4f);
                    times.Add(r.Seconds);
                    best = Math.Max(best, r.Score);
                }
                times.Sort();
                Console.WriteLine(
                    $"  survival median {times[times.Count / 2]:F0} s, 25% {times[times.Count / 4]:F0} s, 75% {times[times.Count * 3 / 4]:F0} s, best score {best}"
                );
                Check(times[times.Count / 4] > 25, "Most runs end almost immediately: too hard");
                Check(
                    times[times.Count * 3 / 4] < 600,
                    "The player model survives ten minutes too often: too easy"
                );
            }
        );
        Test(
            "long: diag: what ends a player-model run",
            () =>
            {
                var kinds = new Dictionary<string, int>();
                for (int seed = 400; seed < 440; seed++)
                {
                    TrafficSimulation last = null;
                    var r = Drive(seed, 600, .38f, .6f, 1.4f, (sim, dt) => last = sim, 3f, .4f);
                    if (!r.Crashed || last == null || last.CrashSlot < 0)
                        continue;
                    var c = last.Cars[last.CrashSlot];
                    string kind =
                        (
                            c.State == CarState.Changing ? "car cutting in"
                            : c.Z > 0 ? "rear-ended"
                            : "side/behind"
                        ) + (last.PlayerChanging ? " while changing lane" : " in lane");
                    kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
                }
                foreach (var k in kinds)
                    Console.WriteLine($"  {k.Value, 3}  {k.Key}");
            }
        );
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
