using System.Collections.Generic;
using UnityEngine;

namespace RoadSway
{
    /// <summary>The game's sound: a cartoon engine and wind made here, and the effects and music
    /// made by Tools/make_sounds.py (all original, nothing downloaded).</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        readonly List<AudioClip> clips = new List<AudioClip>();
        AudioSource engine;
        AudioSource wind;
        AudioSource effects;
        AudioSource music;
        AudioSource menu;
        AudioClip crash;
        AudioClip confirm;
        AudioClip reject;
        AudioClip tap;
        AudioClip record;
        public bool MusicEnabled { get; set; } = true;
        public bool Enabled { get; set; }

        public void Build(bool enabled)
        {
            Enabled = enabled;
            engine = Source("Engine", true);
            // A friendly cartoon engine: a warm buzz (a few soft harmonics) that putters at half
            // its pitch. Two seconds, so every part of it loops seamlessly.
            engine.clip = Clip(
                "Cartoon engine",
                2,
                t =>
                {
                    float w = t * 2 * Mathf.PI * 55;
                    float tone =
                        .30f * Mathf.Sin(w)
                        + .17f * Mathf.Sin(2 * w + .4f)
                        + .09f * Mathf.Sin(3 * w + 1.1f)
                        + .05f * Mathf.Sin(4 * w + 2)
                        + .025f * Mathf.Sin(6 * w);
                    float putter = .78f + .22f * Mathf.Sin(w * .5f);
                    return tone * putter;
                }
            );
            engine.volume = 0;
            engine.Play();
            var random = new System.Random(41);
            float previous = 0;
            wind = Source("Wind", true);
            wind.clip = Clip(
                "Coastal wind",
                2,
                t =>
                {
                    previous = previous * 0.88f + ((float)random.NextDouble() * 2 - 1) * 0.12f;
                    return previous;
                }
            );
            wind.volume = 0;
            wind.Play();
            music = Source("Highway pulse", true);
            music.clip = Resources.Load<AudioClip>("Sounds/Music");
            music.volume = 0;
            music.Play();
            effects = Source("Run feedback", false);
            // Button clicks and the record fanfare: not faded with the run's feedback sounds.
            menu = Source("Menu sounds", false);
            confirm = Resources.Load<AudioClip>("Sounds/LaneChange");
            reject = Resources.Load<AudioClip>("Sounds/LaneBlocked");
            crash = Resources.Load<AudioClip>("Sounds/Crash");
            tap = Resources.Load<AudioClip>("Sounds/Tap");
            record = Resources.Load<AudioClip>("Sounds/Record");
        }

        AudioSource Source(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            return source;
        }

        AudioClip Clip(string name, float duration, System.Func<float, float> sample)
        {
            const int rate = 22050;
            int count = (int)(duration * rate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
                data[i] = sample(i / (float)rate);
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

        public void Step(float speed, float drivingBlend, float feedbackBlend, float dt)
        {
            float blend = Mathf.Clamp01(drivingBlend);
            float level = Enabled ? blend : 0;
            // Switching music off in Settings silences it at once; otherwise it fades.
            music.volume = MusicEnabled
                ? Mathf.MoveTowards(music.volume, Mathf.Lerp(.19f, .34f, blend), dt * .25f)
                : 0;
            engine.volume = Mathf.MoveTowards(
                engine.volume,
                level * (.1f + speed / 2000),
                dt * .4f
            );
            // Keep the synthetic engine in a pleasant band across the wider speed range.
            engine.pitch = Mathf.Lerp(
                engine.pitch,
                Mathf.Min(2.2f, .75f + speed / 200f),
                1 - Mathf.Exp(-dt * 2.5f)
            );
            wind.volume = Mathf.MoveTowards(
                wind.volume,
                level * Mathf.Clamp01(speed / 280f) * .5f,
                dt * .4f
            );
            effects.volume = Enabled ? Mathf.Clamp01(feedbackBlend) : 0;
        }

        public void Confirm()
        {
            if (Enabled)
                effects.PlayOneShot(confirm);
        }

        public void Reject(float volume = 1)
        {
            if (Enabled)
                effects.PlayOneShot(reject, volume);
        }

        public void Crash()
        {
            if (Enabled)
                effects.PlayOneShot(crash);
        }

        /// <summary>A menu button click (it plays even outside a run).</summary>
        public void Tap()
        {
            if (Enabled && tap != null)
                menu.PlayOneShot(tap, .8f);
        }

        /// <summary>The fanfare for a new best distance.</summary>
        public void Record()
        {
            if (Enabled && record != null)
                menu.PlayOneShot(record, .9f);
        }

        public void SilenceEffects()
        {
            effects.Stop();
        }

        void OnDestroy()
        {
            foreach (var clip in clips)
                if (clip != null)
                    Destroy(clip);
        }
    }
}
