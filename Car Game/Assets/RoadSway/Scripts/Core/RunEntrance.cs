using System;

namespace RoadSway
{
    /// <summary>How far along the "Play" animation is (camera move, menu fade, HUD fade, engine sound).</summary>
    public readonly struct RunEntranceState
    {
        public readonly float Menu;
        public readonly float Hud;
        public readonly float DriveAudio;
        public readonly float Feedback;
        public readonly float Camera;

        public RunEntranceState(float time)
        {
            Menu = 1 - Ease(0, .38f, time);
            Hud = Ease(.6f, 1.8f, time);
            DriveAudio = Ease(.1f, 1.8f, time);
            Feedback = Ease(.9f, 1.8f, time);
            Camera = Ease(0, RunEntrance.ControlTime, time);
        }

        static float Ease(float start, float end, float time)
        {
            float t = Math.Max(0, Math.Min(1, (time - start) / (end - start)));
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>Timing of the short animation from the menu to the start of driving.</summary>
    public static class RunEntrance
    {
        public const float ControlTime = 1.4f;
        public const float SettleTime = 1.8f;

        public static RunEntranceState Sample(float time)
        {
            return new RunEntranceState(time);
        }
    }
}
