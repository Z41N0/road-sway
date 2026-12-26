using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>How a run builds up. All the tuning numbers of the game are here.
    /// The player's speed climbs all the time. Traffic comes in rows (one car, or two side by
    /// side); as the run goes on the rows arrive closer together, more of them are pairs, and the
    /// gaps the player has to change lanes in get tighter. Everything is measured in seconds of
    /// driving, so the game asks the same reactions at 150 km/h as at 280 km/h.
    /// (Measure changes with: dotnet run --project Tests/RoadSway.CoreTests -- report)</summary>
    public static class Difficulty
    {
        public const float LaunchSpeed = 120;
        public const float TopSpeed = 300;

        /// <summary>Player speed (km/h) after <paramref name="seconds"/> of driving. The car pulls
        /// away quickly (about 160 at 10 s, so the start is never slow), then climbs steadily:
        /// about 185 at 30 s, 210 at 1 min, 245 at 2 min, 265 at 3 min, approaching 290.</summary>
        public static float PlayerSpeed(float seconds)
        {
            float t = Math.Max(0, seconds);
            float pullAway = QuickGain * (1 - (float)Math.Exp(-t / QuickTime));
            float climb =
                ((TopSpeed - LaunchSpeed) * .95f - QuickGain)
                * (1 - (float)Math.Exp(-t / ClimbTime));
            return LaunchSpeed + pullAway + climb;
        }

        public static float QuickGain = 35;
        public static float QuickTime = 7;
        public static float ClimbTime = 115;

        /// <summary>How far the run has built up: 0 at the start, about .25 at 30 s, .45 at 1 min,
        /// .7 at 2 min, .85 at 3 min, .95 at 5 min, creeping toward 1. The values below move from their
        /// "Start" to their "End" number with it.</summary>
        public static float Pressure(float seconds)
        {
            return 1 - (float)Math.Exp(-Math.Max(0, seconds) / PressureTime);
        }

        public static float PressureTime = 100;

        /// <summary>Traffic cruises at nearly one speed (the left lane a touch faster), so the
        /// spacing it arrives with is the spacing the player meets.</summary>
        public const float TrafficSpeed = 78;

        public static float LaneSpeed(int lane)
        {
            return TrafficSpeed + (1 - lane) * 2;
        }

        /// <summary>Seconds between one row of traffic and the next.</summary>
        public static float RowTime(float pressure)
        {
            return Blend(RowTimeStart, RowTimeEnd, pressure);
        }

        public static float RowTimeStart = 2.1f;
        public static float RowTimeEnd = .9f;

        /// <summary>The tightest gap the game ever asks the player to change lanes in: seconds of
        /// driving between two cars in different lanes (end to end). Roomy for the first minute,
        /// tight late in a run.</summary>
        public static float ComfortTime(float pressure)
        {
            return Blend(ComfortStart, ComfortEnd, pressure);
        }

        public static float ComfortStart = 1.4f;
        public static float ComfortEnd = .8f;

        /// <summary>The comfort gap is never shorter than this (metres), however slow the player is.</summary>
        public static float ComfortMin = 16;

        /// <summary>Chance that a row is meant to be a pair (two cars side by side, one lane open).
        /// Fewer are really placed, because a pair is skipped whenever it would be unfair: about
        /// one row in six is a pair at the start, almost half late in a run.</summary>
        public static float PairChance(float pressure)
        {
            return Blend(PairStart, PairEnd, pressure);
        }

        public static float PairStart = .1f;
        public static float PairEnd = .85f;

        /// <summary>No lane stays empty for more than this many rows in a row, so there is never a
        /// long stretch where the player can sit in one lane with nothing to do.</summary>
        public static float MaxFreeRows(float pressure)
        {
            return Blend(FreeRowsStart, FreeRowsEnd, pressure);
        }

        public static float FreeRowsStart = 4f;
        public static float FreeRowsEnd = 3f;

        /// <summary>A row that makes the player cross two lanes at once (the only open lane is at
        /// the other edge of the road) needs this many comfort gaps of room before it.</summary>
        public static float DoubleMoveRoom = 2.1f;

        /// <summary>Mean seconds between one driver's lane-change ideas: drivers mostly keep their
        /// lane (about one idea every 26 s at the start, every 16 s late in a run), and most
        /// ideas are dropped because the move would be unfair or leave a lane empty.</summary>
        public static float DecisionMean(float pressure)
        {
            return DecisionBase - DecisionDrop * Clamp01(pressure);
        }

        public static float DecisionBase = 26;
        public static float DecisionDrop = 10;

        /// <summary>How long a driver waits between deciding to change lanes and starting to move.</summary>
        public static float SignalTime(float pressure)
        {
            return 1.15f - .4f * Clamp01(pressure);
        }

        /// <summary>Least warning (seconds until the player reaches the car) a driver needs before
        /// moving into the lane the player is driving in.</summary>
        public static float CutInWarning(float pressure)
        {
            return 3.1f - .9f * Clamp01(pressure);
        }

        /// <summary>No traffic car changes lanes closer than this to the player (metres).</summary>
        public static float TurnClearDistance = 25;

        /// <summary>A traffic lane change must be finished at least this long (seconds) before the
        /// player reaches the car, so cars never swerve right in front of the player.</summary>
        public static float TurnClearTime = 1;

        static float Blend(float start, float end, float pressure)
        {
            return start + (end - start) * Clamp01(pressure);
        }

        static float Clamp01(float v)
        {
            return v < 0 ? 0
                : v > 1 ? 1
                : v;
        }
    }
}
