using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>Traffic drivers: when a car signals and changes lane, and how it follows the car ahead.</summary>
    public sealed partial class TrafficSimulation
    {
        void StepDrivers(float h, float pressure)
        {
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (!c.Active)
                    continue;
                if (c.State == CarState.Signaling)
                {
                    c.SignalTime -= h;
                    if (c.SignalTime > 0)
                        continue;
                    // Look again before turning: the player must still be far enough away, and
                    // the gap and a way through must still be there.
                    bool open =
                        !PlayerTooClose(c, c.ChangeDuration) && GapOpen(c, c.TargetLane, .7f);
                    if (open)
                    {
                        // Compare the road with and without the turn starting now.
                        int turn = c.SignalDirection;
                        int target = c.TargetLane;
                        CancelSignal(c);
                        bool before = RoadFair();
                        c.State = CarState.Signaling;
                        c.SignalTime = 0;
                        c.TargetLane = target;
                        c.SignalDirection = turn;
                        open = MoveAllowed(before);
                    }
                    if (open)
                    {
                        c.State = CarState.Changing;
                        c.StartX = c.X;
                        c.ChangeTime = 0;
                        LaneChanges++;
                    }
                    else
                        CancelSignal(c);
                    continue;
                }
                if (c.State != CarState.Cruising)
                    continue;
                c.NextDecision -= h;
                if (c.NextDecision > 0)
                    continue;
                c.NextDecision = NextDecision(c, pressure);
                if (c.Z < 30 || c.Z > SpawnNear)
                    continue;
                int direction = PreferredDirection(c);
                if (!TrySignal(c, direction, pressure))
                    TrySignal(c, -direction, pressure);
            }
        }

        float NextDecision(TrafficCar c, float pressure)
        {
            float mean = Difficulty.DecisionMean(pressure) * (c.Heavy ? 2.2f : 1);
            return .6f + (float)(-Math.Log(1 - random.NextDouble() * .999) * mean);
        }

        /// <summary>Drivers like room: from the middle lane a driver usually heads for the side
        /// with the longer empty stretch (which also fills the gaps a player could rest in).</summary>
        int PreferredDirection(TrafficCar c)
        {
            if (c.Lane == 0)
                return 1;
            if (c.Lane == LaneCount - 1)
                return -1;
            int emptier = EmptyRows(c.Lane - 1, c.Z, c) > EmptyRows(c.Lane + 1, c.Z, c) ? -1 : 1;
            return random.NextDouble() < .75 ? emptier : -emptier;
        }

        bool TrySignal(TrafficCar c, int direction, float pressure)
        {
            int target = c.Lane + direction;
            if (target < 0 || target >= LaneCount || !GapOpen(c, target, 1))
                return false;
            // A turn never creates an awkward stagger with cars in the other lanes.
            if (!Comfortable(target, c.Z, c.Speed, c.Length, c))
                return false;
            // A driver does not leave a lane that would then stay empty for a long stretch
            // (the player could sit in it with nothing to do).
            if (EmptyRows(c.Lane, c.Z, c) > Difficulty.MaxFreeRows(pressure) + .5f)
                return false;
            float signal =
                Difficulty.SignalTime(pressure) * (.85f + .3f * (float)random.NextDouble());
            float duration = (c.Heavy ? 2.1f : 1.35f) + (float)random.NextDouble() * .45f;
            if (PlayerTooClose(c, signal + duration))
                return false;
            // Cutting into the player's path needs enough warning to react to the indicator.
            float closing = (PlayerSpeed - c.Speed) / 3.6f;
            // "Near" covers where the car is, where the finger is taking it and where it is drifting.
            float laneX = LaneX(target);
            bool nearPlayer =
                Math.Abs(PlayerX - laneX) < 2.9f
                || Math.Abs(PlayerTargetX - laneX) < 2.9f
                || Math.Abs(PlayerX + PlayerLateralVelocity * .35f - laneX) < 2.9f;
            if (
                nearPlayer
                && closing > .5f
                && c.Z / closing < signal + duration * .5f + Difficulty.CutInWarning(pressure) - .9f
            )
                return false;
            bool before = RoadFair();
            c.State = CarState.Signaling;
            c.TargetLane = target;
            c.SignalDirection = direction;
            c.SignalTime = signal;
            c.ChangeDuration = duration;
            // A turn may not take away the player's way through (unless it was already gone).
            if (!MoveAllowed(before))
            {
                CancelSignal(c);
                return false;
            }
            return true;
        }

        /// <summary>True when the player is too close for this car to start a lane change that
        /// takes <paramref name="seconds"/>: it would still be moving when the player arrives.</summary>
        bool PlayerTooClose(TrafficCar c, float seconds)
        {
            if (c.Z < -8)
                return false; // well behind the player and falling further back
            if (c.Z < Difficulty.TurnClearDistance)
                return true;
            float closing = (PlayerSpeed - c.Speed) / 3.6f;
            return closing > .5f && c.Z / closing < seconds + Difficulty.TurnClearTime;
        }

        static void CancelSignal(TrafficCar c)
        {
            c.State = CarState.Cruising;
            c.TargetLane = c.Lane;
            c.SignalDirection = 0;
            c.SignalTime = 0;
        }

        /// <summary>Room in <paramref name="lane"/> beside the car, scaled by how fast the gap closes.</summary>
        bool GapOpen(TrafficCar c, int lane, float scale)
        {
            foreach (var o in Cars)
            {
                if (!o.Active || o == c || !Occupies(o, lane))
                    continue;
                float dz = o.Z - c.Z;
                float room = (o.Length + c.Length) * .5f;
                if (dz >= 0)
                {
                    if (dz < (room + 9 + Math.Max(0, c.Speed - o.Speed) * .45f) * scale)
                        return false;
                }
                else if (-dz < (room + 9 + Math.Max(0, o.Speed - c.Speed) * .45f) * scale)
                    return false;
            }
            return true;
        }

        internal static bool Occupies(TrafficCar c, int lane)
        {
            return c.Lane == lane || c.State != CarState.Cruising && c.TargetLane == lane;
        }

        // ---------------------------------------------------------------- following

        void StepFollowing(float h)
        {
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (!c.Active)
                    continue;
                TrafficCar leader = null;
                float best = float.PositiveInfinity;
                foreach (var o in Cars)
                {
                    if (!o.Active || o == c || o.Z <= c.Z)
                        continue;
                    bool shared =
                        Occupies(o, c.Lane)
                        || c.State == CarState.Changing && Occupies(o, c.TargetLane);
                    if (!shared)
                        continue;
                    float gap = o.Z - c.Z - (o.Length + c.Length) * .5f;
                    if (gap < best)
                    {
                        best = gap;
                        leader = o;
                    }
                }
                float desired = c.CruiseSpeed;
                if (leader != null)
                {
                    float keep = 5 + c.Speed / 3.6f * .95f;
                    if (best < keep * 1.6f)
                        desired = Math.Min(desired, leader.Speed + (best - keep) * 1.3f);
                    if (best < 1.5f)
                        desired = Math.Min(desired, leader.Speed - 4);
                }
                desired = Math.Max(0, desired);
                float delta = desired - c.Speed;
                c.Braking = delta < -2.5f;
                c.Speed = Math.Max(0, c.Speed + Math.Max(-32 * h, Math.Min(9 * h, delta)));
                // A driver held up by a slower car sometimes thinks about overtaking sooner.
                if (
                    leader != null
                    && best < 40
                    && leader.Speed < c.CruiseSpeed - 10
                    && c.NextDecision > 4
                    && random.NextDouble() < h * .25
                )
                    c.NextDecision = 1 + (float)random.NextDouble() * 2;
            }
        }
    }
}
