using System;

namespace RoadSway
{
    /// <summary>Small maths helpers: where each recycled road tile sits, and whether two moving cars touch.</summary>
    public static class RoadMath
    {
        public static float TilePosition(int index, float distance, float tileLength, int tileCount)
        {
            float span = tileLength * tileCount;
            float position = (index * tileLength - distance + tileLength * 2) % span;
            if (position < 0)
                position += span;
            return position - tileLength * 2;
        }

        /// <summary>A relative-motion segment against the combined car half extents.</summary>
        public static bool SweptHit(
            float x0,
            float z0,
            float x1,
            float z1,
            float halfWidth,
            float halfLength
        )
        {
            float enter = 0;
            float exit = 1;
            return Slab(x0, x1 - x0, halfWidth, ref enter, ref exit)
                && Slab(z0, z1 - z0, halfLength, ref enter, ref exit);
        }

        static bool Slab(float origin, float delta, float extent, ref float enter, ref float exit)
        {
            if (Math.Abs(delta) < 0.000001f)
                return Math.Abs(origin) <= extent;
            float a = (-extent - origin) / delta;
            float b = (extent - origin) / delta;
            if (a > b)
            {
                float swap = a;
                a = b;
                b = swap;
            }
            enter = Math.Max(enter, a);
            exit = Math.Min(exit, b);
            return enter <= exit;
        }
    }
}
