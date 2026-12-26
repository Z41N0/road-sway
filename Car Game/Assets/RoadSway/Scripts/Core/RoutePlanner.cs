using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>Lane-and-time search over a short forecast (current speeds, known signals and
    /// turns): from each lane and moment, can the player's car still get through by staying or
    /// moving one lane over? Used by the road guard and by autopilots in tests and captures.</summary>
    public sealed class RoutePlanner
    {
        public const float Step = .05f;
        public float Horizon = 6.5f;

        /// <summary>Time the player's car needs to move one lane over (both lanes must stay clear meanwhile).</summary>
        public float LaneChangeTime = .4f;
        public float Margin = .9f;
        bool[] blocked = new bool[0];
        bool[] safe = new bool[0];
        float[] playerTravel = new float[0];
        int steps;
        int change;

        /// <summary>When set, only distant cars (<see cref="TrafficSimulation.IsFar"/>) are forecast.</summary>
        bool farOnly;

        /// <summary>True if some lane the player's car can use right now still has a way through.</summary>
        public bool Passable(TrafficSimulation sim)
        {
            farOnly = false;
            Solve(sim);
            for (int lane = 0; lane < TrafficSimulation.LaneCount; lane++)
                if (StartLane(sim, lane) && safe[lane])
                    return true;
            return false;
        }

        /// <summary>The far road on its own: ignoring nearby cars (the player's to dodge), is there
        /// a way through from at least one lane? (No three-lane walls among distant traffic.)</summary>
        public bool FarRoadOpen(TrafficSimulation sim)
        {
            farOnly = true;
            Solve(sim);
            farOnly = false;
            for (int lane = 0; lane < TrafficSimulation.LaneCount; lane++)
                if (safe[lane])
                    return true;
            return false;
        }

        /// <summary>Autopilot choice: the lane to head for now (stay when staying still leads
        /// through, otherwise the neighbouring lane that does). -1: no way through.</summary>
        public int Choose(TrafficSimulation sim)
        {
            farOnly = false;
            Solve(sim);
            int lanes = TrafficSimulation.LaneCount;
            int current = TrafficSimulation.NearestLane(sim.PlayerX);
            int target = TrafficSimulation.NearestLane(sim.PlayerTargetX);
            // Keep finishing a move that is already under way if it still leads through.
            if (target != current && Math.Abs(target - current) == 1 && CanMove(current, target))
                return target;
            // Stay while the lane itself stays clear for a while; when a car is coming up in it,
            // move over now (to the lane that stays clear longest) instead of at the last moment.
            int soon = change + (int)Math.Ceiling(.7f / Step);
            bool stay = safe[lanes + current] && !blocked[current];
            if (stay && ClearRun(current) > soon)
                return current;
            int best = -1;
            int bestRun = -1;
            for (int d = -1; d <= 1; d += 2)
            {
                int to = current + d;
                if (to < 0 || to >= lanes || !CanMove(current, to))
                    continue;
                int run = ClearRun(to);
                if (run > bestRun)
                {
                    best = to;
                    bestRun = run;
                }
            }
            if (best >= 0 && (!stay || bestRun > ClearRun(current)))
                return best;
            if (stay)
                return current;
            // Straddling two lanes: whichever lane still leads through.
            for (int lane = 0; lane < lanes; lane++)
                if (StartLane(sim, lane) && safe[lane])
                    return lane;
            return -1;
        }

        int ClearRun(int lane)
        {
            int lanes = TrafficSimulation.LaneCount;
            int k = 0;
            while (k <= steps && !blocked[k * lanes + lane])
                k++;
            return k;
        }

        bool CanMove(int from, int to)
        {
            return MoveClear(0, from, to);
        }

        /// <summary>A lane change starting at step <paramref name="k"/>: the car is still in the old
        /// lane's way for the first ~55% of the move and already in the new lane's way for the
        /// last ~55%, then it has to carry on safely from the new lane.</summary>
        bool MoveClear(int k, int from, int to)
        {
            int lanes = TrafficSimulation.LaneCount;
            int end = Math.Min(steps, k + change);
            int leave = Math.Min(end, k + (int)Math.Ceiling(change * .55f));
            int enter = k + (int)Math.Floor(change * .45f);
            for (int j = k; j <= leave; j++)
                if (blocked[j * lanes + from])
                    return false;
            for (int j = Math.Min(enter, end); j <= end; j++)
                if (blocked[j * lanes + to])
                    return false;
            return safe[end * lanes + to];
        }

        static bool StartLane(TrafficSimulation sim, int lane)
        {
            return Math.Abs(sim.PlayerX - TrafficSimulation.LaneX(lane))
                < TrafficSimulation.LaneWidth * .5f + .05f;
        }

        void Solve(TrafficSimulation sim)
        {
            Build(sim);
            int lanes = TrafficSimulation.LaneCount;
            change = Math.Max(1, (int)Math.Ceiling(LaneChangeTime / Step));
            // Beyond the forecast the road is unknown: the last lane-change's worth of steps is
            // left open so a car arriving right at the horizon does not count as a dead end
            // (the next plan, a moment later, sees it properly).
            Array.Clear(
                blocked,
                Math.Max(0, (steps - change) * lanes),
                Math.Min(blocked.Length, (change + 1) * lanes)
            );
            for (int lane = 0; lane < lanes; lane++)
                safe[steps * lanes + lane] = true;
            for (int k = steps - 1; k >= 0; k--)
            for (int lane = 0; lane < lanes; lane++)
            {
                int cell = k * lanes + lane;
                if (blocked[cell])
                {
                    safe[cell] = false;
                    continue;
                }
                bool ok = safe[cell + lanes];
                for (int d = -1; d <= 1 && !ok; d += 2)
                {
                    int to = lane + d;
                    if (to >= 0 && to < lanes)
                        ok = MoveClear(k, lane, to);
                }
                safe[cell] = ok;
            }
        }

        // Forecast scratch: per active car, position/speed and its lane schedule.
        float[] fz = new float[0];
        float[] fs = new float[0];
        float[] fcruise = new float[0];
        float[] flen = new float[0];
        float[] fstart = new float[0];
        float[] fend = new float[0];
        float[] freach = new float[0];
        int[] flane = new int[0];
        int[] ftarget = new int[0];
        bool[] fsignal = new bool[0];

        void Build(TrafficSimulation sim)
        {
            int lanes = TrafficSimulation.LaneCount;
            steps = (int)Math.Ceiling(Horizon / Step);
            int cells = (steps + 1) * lanes;
            if (blocked.Length != cells)
            {
                blocked = new bool[cells];
                safe = new bool[cells];
                playerTravel = new float[steps + 1];
            }
            Array.Clear(blocked, 0, blocked.Length);
            int n = 0;
            foreach (var c in sim.Cars)
                if (c.Active && (!farOnly || sim.IsFar(c)))
                    n++;
            if (fz.Length < n)
            {
                int size = Math.Max(n, sim.Cars.Count);
                fz = new float[size];
                fs = new float[size];
                fcruise = new float[size];
                flen = new float[size];
                fstart = new float[size];
                fend = new float[size];
                freach = new float[size];
                flane = new int[size];
                ftarget = new int[size];
                fsignal = new bool[size];
            }
            n = 0;
            foreach (var c in sim.Cars)
            {
                if (!c.Active || farOnly && !sim.IsFar(c))
                    continue;
                fz[n] = c.Z;
                fs[n] = c.Speed;
                fcruise[n] = c.CruiseSpeed;
                flen[n] = c.Length;
                flane[n] = c.Lane;
                ftarget[n] = c.TargetLane;
                fsignal[n] = c.State == CarState.Signaling;
                // Lane occupancy over time from the car's signal and turn (both lanes while turning).
                fstart[n] =
                    c.State == CarState.Signaling ? Math.Max(0, c.SignalTime)
                    : c.State == CarState.Changing ? 0
                    : float.PositiveInfinity;
                fend[n] =
                    c.State == CarState.Signaling ? fstart[n] + c.ChangeDuration
                    : c.State == CarState.Changing ? c.ChangeDuration - c.ChangeTime
                    : float.PositiveInfinity;
                // Samples are a step apart: at a 55 m/s closing speed the car moves 2.75 m between
                // them, so the reach grows by one step of closing travel.
                float closing = Math.Abs((sim.FixedHeroSpeed ?? sim.PlayerSpeed) - c.Speed) / 3.6f;
                freach[n] =
                    (c.Length + TrafficSimulation.PlayerLength) * .5f + Margin + closing * Step;
                n++;
            }
            float travelled = 0;
            for (int k = 0; k <= steps; k++)
            {
                float t = k * Step;
                playerTravel[k] = travelled;
                int row = k * lanes;
                for (int i = 0; i < n; i++)
                {
                    float z = fz[i] - travelled;
                    if (z > freach[i] || z < -freach[i])
                        continue;
                    if (t < fstart[i])
                        blocked[row + flane[i]] = true;
                    else if (t < fend[i])
                    {
                        blocked[row + flane[i]] = true;
                        blocked[row + ftarget[i]] = true;
                    }
                    else
                        blocked[row + ftarget[i]] = true;
                }
                if (k == steps)
                    break;
                // Advance traffic one step with the same following rule the live road uses, so
                // a car braking behind a slower one is forecast where it will really be.
                for (int i = 0; i < n; i++)
                {
                    bool turning = t >= fstart[i] && t < fend[i];
                    bool signalling = fsignal[i] && t < fstart[i];
                    int laneA = t >= fend[i] ? ftarget[i] : flane[i];
                    int laneB = turning ? ftarget[i] : laneA;
                    float best = float.PositiveInfinity;
                    float leaderSpeed = 0;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || fz[j] <= fz[i])
                            continue;
                        bool jTurning = t >= fstart[j] && t < fend[j];
                        bool jSignal = fsignal[j] && t < fstart[j];
                        int jA = t >= fend[j] ? ftarget[j] : flane[j];
                        int jB = jTurning || jSignal ? ftarget[j] : jA;
                        if (jA != laneA && jB != laneA && (!turning || jA != laneB && jB != laneB))
                            continue;
                        float gap = fz[j] - fz[i] - (flen[i] + flen[j]) * .5f;
                        if (gap < best)
                        {
                            best = gap;
                            leaderSpeed = fs[j];
                        }
                    }
                    float desired = fcruise[i];
                    if (best < float.PositiveInfinity)
                    {
                        float keep = 5 + fs[i] / 3.6f * .95f;
                        if (best < keep * 1.6f)
                            desired = Math.Min(desired, leaderSpeed + (best - keep) * 1.3f);
                        if (best < 1.5f)
                            desired = Math.Min(desired, leaderSpeed - 4);
                    }
                    desired = Math.Max(0, desired);
                    float delta = desired - fs[i];
                    fs[i] = Math.Max(0, fs[i] + Math.Max(-32 * Step, Math.Min(9 * Step, delta)));
                    _ = signalling;
                }
                for (int i = 0; i < n; i++)
                    fz[i] += fs[i] / 3.6f * Step;
                float speed = sim.FixedHeroSpeed ?? Difficulty.PlayerSpeed(sim.Elapsed + t);
                travelled += speed / 3.6f * Step;
            }
        }
    }
}
