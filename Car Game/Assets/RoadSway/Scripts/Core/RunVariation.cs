using System;

namespace RoadSway
{
    /// <summary>Reproducible presentation choices, independent of traffic planning.</summary>
    public sealed class RunVariation
    {
        public readonly int Seed;
        public readonly int[] TileOrder = { 0, 1, 2, 3, 4, 5, 6, 7 };
        public readonly float RoadOffset;
        public readonly float TimeOfDay;

        public RunVariation(int seed)
        {
            Seed = seed;
            var random = new Random(seed);
            RoadOffset = 40 + (float)random.NextDouble() * 560;
            // Road layout varies; every run starts on the daylight phase of its clock.
            TimeOfDay = 0;
            for (int i = TileOrder.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int value = TileOrder[i];
                TileOrder[i] = TileOrder[j];
                TileOrder[j] = value;
            }
        }
    }
}
