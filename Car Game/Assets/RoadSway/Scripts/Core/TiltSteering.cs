using System;

namespace RoadSway
{
    /// <summary>Tilt steering for three lanes, "the car goes where the phone points": with the
    /// phone level (its left-right edge horizontal) the car drives in the middle lane, tilted left
    /// it drives in the left lane, tilted right in the right lane. Level is always the real
    /// horizontal, so a phone that is already tilted when a run starts puts the car in that side
    /// lane. A gap between the angle that takes the car to a side lane (<see cref="SideAngle"/>)
    /// and the one that brings it back (<see cref="CentreAngle"/>) stops it flickering.</summary>
    public sealed class TiltSteering
    {
        /// <summary>Tilt from level (degrees) that takes the car to a side lane.</summary>
        public float SideAngle = 12;

        /// <summary>Back within this of level, the car returns to the middle lane.</summary>
        public float CentreAngle = 6;

        /// <summary>Input smoothing rate (1/s): higher for a clean fused gravity signal.</summary>
        public float Smoothing = 20;

        /// <summary>The smoothed tilt (degrees, positive: right side down).</summary>
        public float Angle { get; private set; }

        /// <summary>-1 left lane, 0 middle lane, 1 right lane.</summary>
        public int Zone { get; private set; }

        bool primed;

        /// <summary>Starts from the phone's current tilt (start of a run, or after a pause): the
        /// lane follows straight away from how the phone is held.</summary>
        public void Reset(float angle)
        {
            if (float.IsNaN(angle) || float.IsInfinity(angle))
                angle = 0;
            Angle = angle;
            Zone =
                angle >= SideAngle ? 1
                : angle <= -SideAngle ? -1
                : 0;
            primed = true;
        }

        /// <summary>Feeds one sample; returns the lane the phone points at (-1, 0, 1).</summary>
        public int Step(float angle, float dt)
        {
            if (float.IsNaN(angle) || float.IsInfinity(angle) || dt <= 0 || float.IsNaN(dt))
                return Zone;
            if (!primed)
                Reset(angle);
            Angle += (angle - Angle) * (1 - (float)Math.Exp(-dt * Smoothing));
            if (Zone == 0)
            {
                if (Angle >= SideAngle)
                    Zone = 1;
                else if (Angle <= -SideAngle)
                    Zone = -1;
            }
            else if (Angle * Zone < CentreAngle)
                Zone =
                    Angle >= SideAngle ? 1
                    : Angle <= -SideAngle ? -1
                    : 0;
            return Zone;
        }
    }
}
