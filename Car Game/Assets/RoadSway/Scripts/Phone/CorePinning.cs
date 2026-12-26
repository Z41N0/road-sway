using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RoadSway
{
    /// <summary>Keeps Unity's main and render threads on the phone's performance cores.
    /// Android's energy-aware scheduler parked the main thread on ~1 GHz efficiency cores
    /// (measured on a Helio G88), where each traffic route proof took ~12 ms instead of
    /// ~2 ms and showed up as stutter. Phones whose cores are all alike are left alone.</summary>
    public static class CorePinning
    {
        public static ulong FastMask { get; private set; }
        public static ulong AllMask { get; private set; }
        public static string Report { get; private set; } = "not applied";

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("libc", SetLastError = true)]
        static extern int sched_setaffinity(int pid, IntPtr size, ref ulong mask);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Detect();
            Apply(true);
        }

        static void Detect()
        {
            var frequencies = new long[64];
            long lowest = long.MaxValue;
            long highest = 0;
            int count = 0;
            for (int cpu = 0; cpu < 64; cpu++)
            {
                string path = "/sys/devices/system/cpu/cpu" + cpu + "/cpufreq/cpuinfo_max_freq";
                try
                {
                    if (!File.Exists(path))
                        break;
                    frequencies[cpu] = long.Parse(File.ReadAllText(path).Trim());
                }
                catch
                {
                    break;
                }
                count = cpu + 1;
                lowest = Math.Min(lowest, frequencies[cpu]);
                highest = Math.Max(highest, frequencies[cpu]);
            }
            ulong fast = 0;
            ulong all = 0;
            for (int cpu = 0; cpu < count; cpu++)
            {
                all |= 1UL << cpu;
                if (frequencies[cpu] > lowest)
                    fast |= 1UL << cpu;
            }
            AllMask = all;
            // Only big.LITTLE layouts are pinned, and only when the fast cluster can take
            // both hot threads.
            FastMask = count > 0 && highest > lowest && CountBits(fast) >= 2 ? fast : 0;
        }

        /// <summary>Pins (or, with false, releases) the main and render threads.</summary>
        public static void Apply(bool pin)
        {
            if (FastMask == 0)
            {
                Report = "uniform cores; not pinned";
                return;
            }
            ulong mask = pin ? FastMask : AllMask;
            int pinned = 0;
            try
            {
                if (sched_setaffinity(0, (IntPtr)8, ref mask) == 0)
                    pinned++;
                foreach (var task in Directory.GetDirectories("/proc/self/task"))
                {
                    string name;
                    try
                    {
                        name = File.ReadAllText(Path.Combine(task, "comm")).Trim();
                    }
                    catch
                    {
                        continue;
                    }
                    if (!name.StartsWith("UnityGfx", StringComparison.Ordinal))
                        continue;
                    if (
                        int.TryParse(Path.GetFileName(task), out int tid)
                        && sched_setaffinity(tid, (IntPtr)8, ref mask) == 0
                    )
                        pinned++;
                }
                Report =
                    (pin ? "pinned " : "released ")
                    + pinned
                    + " threads to mask 0x"
                    + mask.ToString("x");
            }
            catch (Exception error)
            {
                FastMask = 0;
                Report = "pinning unavailable: " + error.GetType().Name;
            }
        }
#else
        public static void Apply(bool pin) { }
#endif

        static int CountBits(ulong value)
        {
            int bits = 0;
            while (value != 0)
            {
                bits += (int)(value & 1);
                value >>= 1;
            }
            return bits;
        }
    }
}
