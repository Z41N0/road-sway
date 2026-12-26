using UnityEngine;

namespace RoadSway
{
    /// <summary>Phone frame-rate keeper. Starts at 80% render resolution with 2x MSAA and hard
    /// shadows, watches frame times while driving and steps down until the game holds 60 fps:
    /// 70% resolution, then 62% without MSAA, then 55% without shadows. The display is asked for
    /// 60 Hz, so a 90/120 Hz panel shows every frame for the same time (no judder). The level is
    /// remembered; each launch retries one level better in case the phone was just busy.</summary>
    public sealed class AdaptiveQuality
    {
        static readonly float[] Scales = { .8f, .7f, .62f, .55f };

        // Saved like the other settings (see RoadSwayGame.Key).
        const string Key = RoadSwayGame.Key + "QualityLevel";
        public int Level { get; private set; }
        int nativeWidth;
        int nativeHeight;
        int frames;
        int slowFrames;
        float settle;
        float window;
        float total;

        public void Begin(int width, int height)
        {
            nativeWidth = width;
            nativeHeight = height;
            Level = Mathf.Clamp(PlayerPrefs.GetInt(Key, 0) - 1, 0, Scales.Length - 1);
            Apply();
        }

        void Apply()
        {
            int shortSide = Mathf.Max(1, Mathf.Min(nativeWidth, nativeHeight));
            int target = Mathf.Min(
                shortSide,
                Mathf.Clamp(Mathf.RoundToInt(shortSide * Scales[Level]), 540, 1080)
            );
            float k = (float)target / shortSide;
            Screen.SetResolution(
                Mathf.RoundToInt(nativeWidth * k),
                Mathf.RoundToInt(nativeHeight * k),
                FullScreenMode.FullScreenWindow,
                new RefreshRate { numerator = 60, denominator = 1 }
            );
            QualitySettings.antiAliasing = Level >= 2 ? 0 : 2;
            QualitySettings.shadows = Level >= 3 ? ShadowQuality.Disable : ShadowQuality.HardOnly;
            settle = 2.5f;
            window = total = 0;
            frames = slowFrames = 0;
            Debug.Log(
                $"QUALITY level {Level}: {Mathf.RoundToInt(nativeWidth * k)}x{Mathf.RoundToInt(nativeHeight * k)}, msaa {QualitySettings.antiAliasing}, shadows {QualitySettings.shadows}"
            );
        }

        /// <summary>Feeds one driving frame. Returns true when the level changed.</summary>
        public bool Sample(float dt)
        {
            if (settle > 0)
            {
                settle -= dt;
                return false;
            }
            window += dt;
            total += dt;
            frames++;
            if (dt > .025f)
                slowFrames++;
            if (window < 3)
                return false;
            float mean = total / Mathf.Max(1, frames);
            float slowShare = slowFrames / (float)Mathf.Max(1, frames);
            window = total = 0;
            frames = slowFrames = 0;
            if ((mean > .0185f || slowShare > .08f) && Level < Scales.Length - 1)
            {
                Level++;
                PlayerPrefs.SetInt(Key, Level);
                PlayerPrefs.Save();
                Apply();
                return true;
            }
            if (PlayerPrefs.GetInt(Key, 0) != Level)
            {
                PlayerPrefs.SetInt(Key, Level);
                PlayerPrefs.Save();
            }
            return false;
        }
    }
}
