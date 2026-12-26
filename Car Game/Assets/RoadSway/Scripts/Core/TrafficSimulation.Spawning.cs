using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>New traffic: the steady flow of rows (one car or two side by side) arriving in the haze, with fair gaps.</summary>
    public sealed partial class TrafficSimulation
    {
        void SpawnTraffic()
        {
            SpawnRow(true);
        }

        /// <summary>Seconds until the player reaches a point <paramref name="z"/> metres ahead
        /// (the player keeps speeding up on the way, so it is sooner than at today's speed).</summary>
        public float ArrivalTime(float z)
        {
            float now = Math.Max(
                5,
                ((FixedHeroSpeed ?? PlayerSpeed) - Difficulty.TrafficSpeed) / 3.6f
            );
            float time = Math.Max(0, z) / now;
            if (FixedHeroSpeed.HasValue)
                return time;
            // Two rounds of "average of the closing speed now and on arrival" are close enough.
            for (int round = 0; round < 2; round++)
            {
                float then = Math.Max(
                    5,
                    (Difficulty.PlayerSpeed(Elapsed + time) - Difficulty.TrafficSpeed) / 3.6f
                );
                time = Math.Max(0, z) / ((now + then) * .5f);
            }
            return time;
        }

        /// <summary>Closing speed (m/s) when the player reaches a point <paramref name="z"/> metres
        /// ahead (the player keeps speeding up meanwhile).</summary>
        public float ClosingAt(float z)
        {
            float v = FixedHeroSpeed ?? Difficulty.PlayerSpeed(Elapsed + ArrivalTime(z));
            return Math.Max(5, (v - Difficulty.TrafficSpeed) / 3.6f);
        }

        /// <summary>How far the run will have built up (0..1) when the player reaches a point
        /// <paramref name="z"/> metres ahead: traffic is laid out for the moment it is met.</summary>
        public float PressureAt(float z)
        {
            return Difficulty.Pressure(Elapsed + ArrivalTime(z));
        }

        /// <summary>End-to-end gap (m) between cars in different lanes, <paramref name="z"/> metres
        /// ahead, that leaves the player time to change lane between them.</summary>
        public float ComfortGapAt(float z)
        {
            return Math.Max(
                Difficulty.ComfortMin,
                ClosingAt(z) * Difficulty.ComfortTime(PressureAt(z))
            );
        }

        /// <summary>Cars in different lanes closer than this (end to end) count as side by side.</summary>
        public const float SideBySide = 3;

        /// <summary>True if a car in <paramref name="lane"/> at <paramref name="z"/> keeps every
        /// spacing comfortable when the player gets there: cars in other lanes are side by side or
        /// a comfort gap apart, cars in the same lane further still.</summary>
        public bool Comfortable(int lane, float z, float speed, float length, TrafficCar ignore)
        {
            foreach (var o in Cars)
            {
                if (!o.Active || o == ignore)
                    continue;
                float near = Math.Max(0, Math.Min(z, o.Z));
                float closing = ClosingAt(near);
                // Where the two will be relative to each other when the player reaches them.
                float t = near / closing;
                float dz = (z - o.Z) + (speed - o.Speed) / 3.6f * t;
                float gap = Math.Abs(dz) - (length + o.Length) * .5f;
                float comfort = ComfortGapAt(near);
                if (Occupies(o, lane))
                {
                    if (gap < Math.Max(30, comfort))
                        return false;
                    continue;
                }
                if (gap <= SideBySide)
                    continue;
                if (gap < comfort)
                    return false;
            }
            return true;
        }

        int pairDecided = -1;

        // Scratch for OrderLanes: how much each lane "wants" the next car, and the lanes best first.
        readonly float[] laneWeight = new float[LaneCount];
        readonly int[] laneOrder = new int[LaneCount];

        /// <summary>Adds the next piece of the steady flow beyond the furthest car: a partner beside
        /// it (a pair) or a new row one row-time further on. Everything is laid out for the moment
        /// the player gets there. Returns false when nothing is due.</summary>
        bool SpawnRow(bool live)
        {
            TrafficCar lead = null;
            foreach (var c in Cars)
                if (c.Active && (lead == null || c.Z > lead.Z))
                    lead = c;
            if (lead == null)
                return TrySpawn(random.Next(LaneCount), SpawnNear, live) >= 0;
            float closing = ClosingAt(lead.Z);
            float pressure = PressureAt(lead.Z);
            float rowLength = Math.Max(
                Difficulty.ComfortMin * 1.3f,
                closing * Difficulty.RowTime(pressure)
            );
            int rowCars = 0;
            foreach (var c in Cars)
                if (
                    c.Active
                    && Math.Abs(c.Z - lead.Z) < (c.Length + lead.Length) * .5f + SideBySide
                )
                    rowCars++;
            // A pair: a second car side by side with the lead car (aligned for when the player arrives).
            if (rowCars == 1 && pairDecided != lead.Id)
            {
                pairDecided = lead.Id;
                if (random.NextDouble() < Difficulty.PairChance(pressure))
                {
                    OrderLanes(lead.Z, rowLength, pressure);
                    foreach (int lane in laneOrder)
                    {
                        if (lane == lead.Lane || !PairReachable(lead, lane))
                            continue;
                        float speed =
                            Difficulty.LaneSpeed(lane) + ((float)random.NextDouble() * 2 - 1) * .8f;
                        float z = lead.Z - (speed - lead.Speed) / 3.6f * (lead.Z / closing);
                        if (TrySpawn(lane, z, live, speed) >= 0)
                        {
                            Pairs++;
                            return true;
                        }
                    }
                }
            }
            // The next row: one row-time further on (a little uneven, so it never feels like a grid).
            float gap = rowLength * (.9f + .32f * (float)random.NextDouble()) + 4.5f;
            float next = lead.Z + gap;
            if (live && next > SpawnFar + 25)
                return false;
            if (!live && next > SpawnFar)
                return false;
            if (live)
                next = Math.Max(next, SpawnNear);
            for (int attempt = 0; attempt < 4; attempt++, next += 8)
            {
                OrderLanes(next, rowLength, pressure);
                foreach (int lane in laneOrder)
                    if (TrySpawn(lane, next, live) >= 0)
                        return true;
            }
            return false;
        }

        /// <summary>Fills <see cref="laneOrder"/> with the lanes to try for a new car at
        /// <paramref name="z"/>, best first. Lanes that have been empty longer are more likely, and a
        /// lane that has been empty for too many rows always comes first: the traffic keeps the
        /// player moving, with no long stretch where one lane stays free and no fixed pattern.</summary>
        void OrderLanes(float z, float rowLength, float pressure)
        {
            float limit = Difficulty.MaxFreeRows(pressure);
            for (int lane = 0; lane < LaneCount; lane++)
            {
                // The furthest car in this lane (ahead of the player), and the empty road beyond it.
                float last = 0;
                foreach (var c in Cars)
                    if (c.Active && Occupies(c, lane))
                        last = Math.Max(last, c.Z);
                float freeRows = Math.Max(0, z - last) / rowLength;
                laneWeight[lane] = freeRows >= limit ? 1000 + freeRows : .15f + freeRows;
            }
            // Draw the lanes one after another; a heavier lane is likelier to be drawn first.
            for (int place = 0; place < LaneCount; place++)
            {
                float total = 0;
                for (int lane = 0; lane < LaneCount; lane++)
                    total += laneWeight[lane];
                float pick = (float)random.NextDouble() * total;
                int chosen = -1;
                for (int lane = 0; lane < LaneCount; lane++)
                {
                    if (laneWeight[lane] <= 0)
                        continue;
                    chosen = lane;
                    pick -= laneWeight[lane];
                    if (pick < 0)
                        break;
                }
                laneOrder[place] = chosen;
                laneWeight[chosen] = 0;
            }
        }

        /// <summary>The empty road in <paramref name="lane"/> around the point <paramref name="z"/>,
        /// counted in rows: from the nearest car behind that point (or the player) to the nearest
        /// car beyond it (or the far end of the traffic). <paramref name="ignore"/> is left out.</summary>
        float EmptyRows(int lane, float z, TrafficCar ignore)
        {
            float behind = 0;
            float ahead = float.PositiveInfinity;
            float far = z;
            foreach (var o in Cars)
            {
                if (!o.Active || o == ignore)
                    continue;
                far = Math.Max(far, o.Z);
                if (!Occupies(o, lane))
                    continue;
                if (o.Z < z)
                    behind = Math.Max(behind, o.Z);
                else
                    ahead = Math.Min(ahead, o.Z);
            }
            if (float.IsPositiveInfinity(ahead))
                ahead = far;
            float rowLength = Math.Max(
                Difficulty.ComfortMin * 1.3f,
                ClosingAt(z) * Difficulty.RowTime(PressureAt(z))
            );
            return Math.Max(0, ahead - behind) / rowLength;
        }

        /// <summary>A pair leaves one lane open. If that lane is at one edge of the road and a
        /// player passing the row before could be driving at the other edge, they would have to
        /// cross two lanes between the two rows: that is only allowed with extra room.</summary>
        bool PairReachable(TrafficCar lead, int lane)
        {
            int open = 3 - lead.Lane - lane;
            if (open == 1)
                return true; // the middle lane is one move from anywhere
            // The row before the pair: where it is and which lanes it blocks.
            float best = float.NegativeInfinity;
            int mask = 0;
            foreach (var c in Cars)
            {
                if (!c.Active || c.Z >= lead.Z - (c.Length + lead.Length) * .5f - SideBySide)
                    continue;
                if (c.Z > best + SideBySide + c.Length)
                {
                    best = c.Z;
                    mask = 1 << c.Lane;
                }
                else if (Math.Abs(c.Z - best) < SideBySide + c.Length)
                    mask |= 1 << c.Lane;
            }
            if (best == float.NegativeInfinity || best < 0)
                return true;
            int otherEdge = 2 - open;
            if ((mask & (1 << otherEdge)) != 0)
                return true; // that lane is blocked in the row before: nobody comes from there
            return lead.Z - best - lead.Length >= ComfortGapAt(best) * Difficulty.DoubleMoveRoom;
        }

        int TrySpawn(int lane, float z, bool live, float speedOverride = -1)
        {
            bool heavy = random.NextDouble() < .17;
            // A car that looks different from its neighbours first (of the wished size, then of
            // the other size); a look-alike only when nothing else is free.
            int slot = PickSlot(heavy, z, true);
            if (slot < 0)
                slot = PickSlot(!heavy, z, true);
            if (slot < 0)
                slot = PickSlot(heavy, z, false);
            if (slot < 0)
                slot = PickSlot(!heavy, z, false);
            if (slot < 0)
                return -1;
            var c = Cars[slot];
            // Same-lane room, and never a third lane closed beside the new car (no rolling walls).
            int covered = 0;
            for (int l = 0; l < LaneCount; l++)
            {
                if (l == lane)
                    continue;
                foreach (var o in Cars)
                    if (
                        o.Active
                        && Occupies(o, l)
                        && Math.Abs(o.Z - z) < (o.Length + c.Length) * .5f + 16
                    )
                    {
                        covered++;
                        break;
                    }
            }
            if (covered >= LaneCount - 1)
                return -1;
            foreach (var o in Cars)
                if (
                    o.Active
                    && Occupies(o, lane)
                    && Math.Abs(o.Z - z) < (o.Length + c.Length) * .5f + 30
                )
                    return -1;
            float drift = ((float)random.NextDouble() * 2 - 1) * .8f - (heavy ? 1 : 0);
            float speed = speedOverride > 0 ? speedOverride : Difficulty.LaneSpeed(lane) + drift;
            if (speedOverride > 0)
                drift = speed - Difficulty.LaneSpeed(lane);
            if (!Comfortable(lane, z, speed, c.Length, null))
                return -1;
            c.Id = nextId++;
            c.Active = true;
            c.Lane = c.TargetLane = lane;
            c.X = c.StartX = LaneX(lane);
            c.Z = z;
            c.Speed = c.CruiseSpeed = speed;
            c.Drift = drift;
            c.State = CarState.Cruising;
            c.SignalDirection = 0;
            c.SignalTime = 0;
            c.ChangeTime = 0;
            c.Passed = false;
            c.MinClearance = float.PositiveInfinity;
            c.Heading = 0;
            c.Braking = false;
            c.NextDecision =
                (live ? 1.5f : 4) + (float)random.NextDouble() * Difficulty.DecisionMean(Pressure);
            if (live && (!guardPlanner.FarRoadOpen(this) || !RoadOpen()))
            {
                c.Active = false;
                return -1;
            }
            Spawns++;
            return slot;
        }

        /// <summary>Puts a car on the road directly (tests, tutorials). Returns false if the slot is busy.</summary>
        public bool Place(int slot, int lane, float z, float speed)
        {
            if (
                slot < 0
                || slot >= Cars.Count
                || Cars[slot].Active
                || lane < 0
                || lane >= LaneCount
            )
                return false;
            var c = Cars[slot];
            c.Id = nextId++;
            c.Active = true;
            c.Lane = c.TargetLane = lane;
            c.X = c.StartX = LaneX(lane);
            c.Z = z;
            c.Speed = c.CruiseSpeed = speed;
            c.State = CarState.Cruising;
            c.SignalDirection = 0;
            c.SignalTime = 0;
            c.ChangeTime = 0;
            c.Passed = false;
            c.MinClearance = float.PositiveInfinity;
            c.Heading = 0;
            c.Braking = false;
            c.NextDecision = float.PositiveInfinity;
            return true;
        }

        /// <summary>Tests: turn traffic arrivals and the road guard off.</summary>
        public bool AutoTraffic = true;

        /// <summary>Two cars that look the same (same model and paint) are never placed closer
        /// than this (metres along the road), when another free car can be used instead.</summary>
        const float SameLookGap = 90;

        /// <summary>Picks a free car for a new arrival at <paramref name="z"/>. With
        /// <paramref name="varied"/>, only cars that look different from every car near that spot.</summary>
        int PickSlot(bool heavy, float z, bool varied)
        {
            int count = 0;
            int chosen = -1;
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (c.Active || c.Heavy != heavy)
                    continue;
                if (varied && SameLookNear(c.Look, z))
                    continue;
                count++;
                if (random.Next(count) == 0)
                    chosen = i;
            }
            return chosen;
        }

        bool SameLookNear(int look, float z)
        {
            if (look < 0)
                return false;
            foreach (var o in Cars)
                if (o.Active && o.Look == look && Math.Abs(o.Z - z) < SameLookGap)
                    return true;
            return false;
        }
    }
}
