using System;

namespace RoadSway
{
    /// <summary>How much the car body leans and slides at one moment of a refused lane change.</summary>
    public readonly struct SteeringReboundPose
    {
        public readonly float Offset;
        public readonly float Yaw;
        public readonly float Roll;

        public SteeringReboundPose(float pulse, int direction, float travel)
        {
            Offset = direction * travel * pulse;
            Yaw = direction * 1.2f * pulse;
            Roll = -direction * 1.2f * pulse;
        }
    }

    /// <summary>A small body-only response. Never changes lane, collision position or camera target.</summary>
    public sealed class SteeringRebound
    {
        const float Duration = .38f;
        float age = Duration;
        float travel;
        int direction;
        public bool Active
        {
            get { return age < Duration; }
        }

        public void Trigger(int requested, float safeTravel)
        {
            if (Math.Abs(requested) != 1 || age < Duration && requested == direction)
                return;
            direction = requested;
            travel = Math.Max(0, Math.Min(.16f, safeTravel));
            age = 0;
        }

        public SteeringReboundPose Step(float dt)
        {
            age = Math.Min(Duration, age + Math.Max(0, dt));
            float t = age / Duration;
            float pulse = t < .26f ? Ease(t / .26f) : 1 - Ease((t - .26f) / .74f);
            return new SteeringReboundPose(pulse, direction, travel);
        }

        public void Reset()
        {
            age = Duration;
            travel = 0;
            direction = 0;
        }

        static float Ease(float t)
        {
            return t * t * (3 - 2 * t);
        }
    }
}
