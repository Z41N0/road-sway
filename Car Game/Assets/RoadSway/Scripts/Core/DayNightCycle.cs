using System;

namespace RoadSway
{
    /// <summary>Everything the lighting needs at one moment of the day: how bright it is, where the sun
    /// and moon are, and how cloudy it is.</summary>
    public readonly struct DayNightState
    {
        public readonly float Daylight;
        public readonly float Night;
        public readonly float Dusk;
        public readonly float Sun;
        public readonly float Moon;
        public readonly float Ambient;
        public readonly float SunElevation;
        public readonly float SunAzimuth;
        public readonly float MoonElevation;
        public readonly float MoonAzimuth;
        public readonly float CloudCoverage;
        public readonly float CloudDrift;
        public readonly float SunShadow;
        public readonly float MoonShadow;

        public DayNightState(float daylight, float night, float dusk, float orbit, float elapsed)
        {
            Daylight = daylight;
            Night = night;
            Dusk = dusk;
            Sun = 1.12f * Smooth(.16f, .72f, daylight);
            Moon = .28f * night;
            Ambient = .14f + .86f * daylight;
            // Higher arcs produce compact shadows; low horizon shadows dissolve away.
            SunElevation = -12 + 60 * daylight;
            MoonElevation = -10 + 50 * (1 - daylight);
            // The sun stands behind the camera (and a little to the left), so the cars the player
            // looks at are lit, as on the app icon, instead of seen against the light.
            SunAzimuth = 162 + 5 * orbit;
            // The moon also stands behind the camera, so the cars are lit from behind at night too.
            MoonAzimuth = 166 - 5 * orbit;
            SunShadow = .62f * Smooth(14, 32, SunElevation) * Smooth(.45f, .8f, 1 - night);
            MoonShadow = .38f * Smooth(14, 30, MoonElevation) * Smooth(.45f, .8f, night);
            // Weather has its own ten-minute rhythm rather than repeating at every dusk.
            // Light, bright-day clouds that never dim the sun much.
            CloudCoverage = .04f + .1f * (1 - (float)Math.Cos(elapsed / 600 * Math.PI * 2));
            CloudDrift = elapsed * .003f;
        }

        static float Smooth(float a, float b, float x)
        {
            x = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return x * x * (3 - 2 * x);
        }
    }

    /// <summary>The day slowly turns to night over a 25 minute cycle that follows driving time.</summary>
    public static class DayNightCycle
    {
        // 25 minutes: a typical run stays in bright daylight; long runs still reach dusk.
        public const float Period = 1500;

        public static DayNightState Sample(float elapsed)
        {
            double phase = Math.Max(0, elapsed) % Period / Period * Math.PI * 2;
            float daylight = (float)(.5 + .5 * Math.Cos(phase));
            float t = Math.Max(0, Math.Min(1, (daylight - .12f) / .53f));
            float night = 1 - t * t * (3 - 2 * t);
            float dusk = (float)Math.Exp(-Math.Pow((daylight - .4f) / .2f, 2));
            return new DayNightState(
                daylight,
                night,
                dusk,
                (float)Math.Sin(phase),
                Math.Max(0, elapsed)
            );
        }
    }
}
