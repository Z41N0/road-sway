using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>The road guard: never lets distant traffic close all three lanes at once.</summary>
    public sealed partial class TrafficSimulation
    {
        /// <summary>The player's way through from where the car is now (strict planner), and no
        /// three-lane wall among the distant traffic.</summary>
        bool RoadFair()
        {
            return guardPlanner.Passable(this) && guardPlanner.FarRoadOpen(this);
        }

        /// <summary>The bare minimum: an exact (lenient) way through from where the player is.</summary>
        bool RoadOpen()
        {
            return exactPlanner.Passable(this);
        }

        readonly RoutePlanner exactPlanner = new RoutePlanner();

        /// <summary>A driver's move is allowed if the road stays fair, or (when it already was not)
        /// at least still has an exact way through.</summary>
        bool MoveAllowed(bool fairBefore)
        {
            return fairBefore ? RoadFair() : RoadOpen();
        }

        /// <summary>Every 0.2 s: if distant traffic (75 m+, where a correction reads as ordinary
        /// driving) has closed every lane at once, cancel a signal or ease one car's speed until a
        /// way through opens. Nearer traffic is the player's to read and dodge.</summary>
        void Guard()
        {
            if (guardPlanner.FarRoadOpen(this))
                return;
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (!c.Active || !IsFar(c) || c.State != CarState.Signaling)
                    continue;
                CancelSignal(c);
                if (guardPlanner.FarRoadOpen(this))
                {
                    GuardFixes++;
                    return;
                }
            }
            foreach (float change in new[] { -16f, 14f, -28f, 24f })
                for (int i = 0; i < Cars.Count; i++)
                {
                    var c = Cars[i];
                    if (!c.Active || !IsFar(c))
                        continue;
                    float speed = c.Speed;
                    float cruise = c.CruiseSpeed;
                    // Visible cars only change their intended speed (and get there smoothly); the
                    // forecast follows that, so the correction is judged as it will really play out.
                    c.CruiseSpeed = Math.Max(45, Math.Min(PlayerSpeed - 15, cruise + change));
                    if (c.Z > 240)
                        c.Speed = Math.Max(45, Math.Min(PlayerSpeed - 15, speed + change));
                    if (guardPlanner.FarRoadOpen(this))
                    {
                        GuardFixes++;
                        return;
                    }
                    c.Speed = speed;
                    c.CruiseSpeed = cruise;
                }
            // Last resort: a car still inside the haze quietly leaves the road.
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (!c.Active || c.Z < 240)
                    continue;
                c.Active = false;
                if (guardPlanner.FarRoadOpen(this))
                {
                    GuardFixes++;
                    return;
                }
                c.Active = true;
            }
            GuardFailures++;
        }
    }
}
