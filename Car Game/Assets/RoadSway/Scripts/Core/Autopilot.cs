using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>A driving robot for tests and captures: plans with <see cref="RoutePlanner"/> and
    /// changes lanes one at a time, optionally acting on its decisions after a reaction delay.</summary>
    public sealed class Autopilot
    {
        public readonly RoutePlanner Planner = new RoutePlanner();

        /// <summary>Tried first: a roomier plan, so the robot moves early instead of at the last moment.</summary>
        public readonly RoutePlanner Cautious = new RoutePlanner
        {
            LaneChangeTime = .6f,
            Margin = 2.2f,
        };

        /// <summary>Last resort when nothing leads through the whole forecast: survive the next seconds.</summary>
        public readonly RoutePlanner Short = new RoutePlanner { Horizon = 2.2f };
        public float Reaction;

        /// <summary>Human-like unevenness (0 = a robot): the reaction time drifts from moment to
        /// moment, typically by this share (.4 = often 40% slower or faster), so a model player
        /// is sometimes caught napping like a real one.</summary>
        public float ReactionSpread;

        /// <summary>Seed for the unevenness, so a test run can be repeated exactly.</summary>
        public int Seed = 1;
        public int NoWayMoments;
        float clock;
        float think;
        float mood = 1;
        float moodTime;
        Random random = new Random(1);
        int desired = -1;
        readonly Queue<KeyValuePair<float, int>> pending = new Queue<KeyValuePair<float, int>>();

        public void Reset()
        {
            clock = think = moodTime = 0;
            mood = 1;
            random = new Random(Seed);
            pending.Clear();
            NoWayMoments = 0;
            desired = -1;
        }

        public void Act(TrafficSimulation sim, float dt)
        {
            clock += dt;
            think -= dt;
            moodTime -= dt;
            if (ReactionSpread > 0 && moodTime <= 0)
            {
                // A new "how alert am I" value a couple of times a second (bell-shaped).
                moodTime = .5f;
                double bell =
                    Math.Sqrt(-2 * Math.Log(1 - random.NextDouble()))
                    * Math.Cos(2 * Math.PI * random.NextDouble());
                mood = (float)Math.Exp(bell * ReactionSpread);
            }
            if (think <= 0)
            {
                think = .05f;
                int lane = Cautious.Choose(sim);
                if (lane < 0)
                    lane = Planner.Choose(sim);
                if (lane < 0)
                    lane = Short.Choose(sim);
                if (lane < 0)
                    NoWayMoments++;
                else
                    pending.Enqueue(new KeyValuePair<float, int>(clock + Reaction * mood, lane));
            }
            while (pending.Count > 0 && pending.Peek().Key <= clock)
                desired = pending.Dequeue().Value;
            if (desired >= 0 && desired != sim.PlayerLane && !sim.PlayerChanging)
                sim.RequestLaneChange(Math.Sign(desired - sim.PlayerLane));
        }
    }
}
