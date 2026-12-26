using UnityEngine;

namespace RoadSway
{
    /// <summary>The crash, drawn in the game's cartoon style (flat colours, the same near-black
    /// outline as the cars and buttons): a quick white flash and shock ring at the point of
    /// impact, a "poof" of dust puffs blown out from it, hot yellow-orange spark streaks and car
    /// pieces flying off, tyre smoke while the car slews round, and grey engine smoke curling up
    /// from the bonnet once it has stopped. All textures are made here. Dust and tyre smoke live
    /// in a "road" space that slides backwards with the road, so they are left behind.</summary>
    public sealed class CrashEffects : MonoBehaviour
    {
        static readonly Color SparkHot = new Color(1, .93f, .5f);
        static readonly Color SparkOrange = new Color(1, .56f, .1f);

        ParticleSystem flash;
        ParticleSystem ring;
        ParticleSystem dust;
        ParticleSystem sparks;
        ParticleSystem debris;
        ParticleSystem smoke;
        ParticleSystem engine;
        ParticleSystem[] all;
        Transform road;
        Material flashMaterial;
        Material ringMaterial;
        Material sparkMaterial;
        Material chipMaterial;
        Material puffMaterial;
        Material engineMaterial;
        Texture2D disc;
        Texture2D ringTexture;
        Texture2D dot;
        Texture2D chip;
        Texture2D puff;
        float smokeCarry;
        float engineCarry;

        public static CrashEffects Create(Transform parent)
        {
            var go = new GameObject("Crash effects");
            go.transform.SetParent(parent, false);
            var effects = go.AddComponent<CrashEffects>();
            effects.Build();
            return effects;
        }

        void Build()
        {
            road = new GameObject("Crash road space").transform;
            road.SetParent(transform, false);
            var shader = Shader.Find("Sprites/Default");
            disc = Disc(96);
            ringTexture = Ring(96);
            dot = Dot(32);
            chip = Chip(40);
            puff = Puff(96);
            flashMaterial = new Material(shader) { name = "Crash flash", mainTexture = disc };
            ringMaterial = new Material(shader) { name = "Crash ring", mainTexture = ringTexture };
            sparkMaterial = new Material(shader) { name = "Crash sparks", mainTexture = dot };
            chipMaterial = new Material(shader) { name = "Crash pieces", mainTexture = chip };
            puffMaterial = new Material(shader) { name = "Crash smoke", mainTexture = puff };
            engineMaterial = new Material(shader) { name = "Engine smoke", mainTexture = puff };

            // The impact: a very quick white flash.
            flash = System("Impact flash", flashMaterial, 4, false);
            var main = flash.main;
            main.startLifetime = .13f;
            main.startSize = 1.7f;
            var grow = flash.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(
                    new Keyframe(0, .35f),
                    new Keyframe(.35f, 1.05f),
                    new Keyframe(1, .8f)
                )
            );
            flash.GetComponent<ParticleSystemRenderer>().sortMode =
                ParticleSystemSortMode.YoungestInFront;
            var fade = flash.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, Color.white, 1, .45f);

            // A white shock ring that spreads out from the hit.
            ring = System("Impact ring", ringMaterial, 2, false);
            main = ring.main;
            main.startLifetime = .34f;
            main.startSize = 3.6f;
            grow = ring.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(
                1,
                AnimationCurve.EaseInOut(0, .3f, 1, 1.35f)
            );
            fade = ring.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, Color.white, .9f, .2f);

            // The "poof": round dust puffs blown out sideways from the hit, quickly slowing down.
            dust = System("Impact dust", puffMaterial, 24, true);
            main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.7f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.white,
                new Color(.88f, .9f, .94f)
            );
            var drag = dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0;
            drag.dampen = .14f;
            grow = dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(
                    new Keyframe(0, .4f),
                    new Keyframe(.25f, 1),
                    new Keyframe(.7f, 1.1f),
                    new Keyframe(1, 0)
                )
            );

            // Hot spark streaks: outlined dots stretched along their path, yellow to orange.
            sparks = System("Spark streaks", sparkMaterial, 60, false);
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .55f);
            main.startSize = new ParticleSystem.MinMaxCurve(.17f, .26f);
            main.startColor = new ParticleSystem.MinMaxGradient(SparkHot, SparkOrange);
            main.gravityModifier = 1.6f;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.2f;
            renderer.velocityScale = .075f;
            var shrink = sparks.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(
                1,
                AnimationCurve.EaseInOut(0, 1, 1, .3f)
            );

            // Car pieces: little outlined chips in the car's yellow, white and dark trim.
            debris = System("Car pieces", chipMaterial, 30, false);
            main = debris.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.13f, .26f);
            var pieces = new Gradient();
            pieces.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1, .82f, .08f), 0),
                    new GradientColorKey(new Color(1, .82f, .08f), .45f),
                    new GradientColorKey(new Color(.95f, .96f, .98f), .55f),
                    new GradientColorKey(new Color(.95f, .96f, .98f), .75f),
                    new GradientColorKey(new Color(.2f, .24f, .3f), .85f),
                    new GradientColorKey(new Color(.2f, .24f, .3f), 1),
                },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) }
            );
            main.startColor = new ParticleSystem.MinMaxGradient(pieces)
            {
                mode = ParticleSystemGradientMode.RandomColor,
            };
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = 2.2f;
            var shape = debris.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = .3f;
            var spin = debris.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-10, 10);

            // Round cartoon tyre smoke, left on the road.
            smoke = System("Smoke puffs", puffMaterial, 120, true);
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(.45f, .85f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.white,
                new Color(.86f, .89f, .95f)
            );
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = -.06f;
            shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .35f;
            grow = smoke.sizeOverLifetime;
            grow.enabled = true;
            // Puffs pop up quickly, swell, then shrink away (cartoon smoke does not thin out).
            grow.size = new ParticleSystem.MinMaxCurve(1, PuffCurve());
            fade = smoke.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, Color.white, .95f, .85f);
            var turn = smoke.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.8f, .8f);

            // Grey engine smoke curling up from the bonnet of the wrecked car.
            engine = System("Engine smoke", engineMaterial, 40, false);
            main = engine.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.5f, .75f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.5f, .52f, .56f),
                new Color(.64f, .66f, .7f)
            );
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            grow = engine.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(
                    new Keyframe(0, .4f),
                    new Keyframe(.3f, 1),
                    new Keyframe(.75f, 1.5f),
                    new Keyframe(1, 0)
                )
            );
            turn = engine.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.9f, .9f);

            all = new[] { flash, ring, dust, sparks, debris, smoke, engine };
        }

        ParticleSystem System(string name, Material material, int max, bool onRoad)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.startSpeed = 0;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = onRoad ? road : transform;
            main.useUnscaledTime = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static AnimationCurve PuffCurve()
        {
            return new AnimationCurve(
                new Keyframe(0, .35f),
                new Keyframe(.18f, 1),
                new Keyframe(.7f, 1.25f),
                new Keyframe(1, 0)
            );
        }

        static Gradient Fade(Color from, Color to, float alpha, float holdUntil = .4f)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[]
                {
                    new GradientAlphaKey(alpha, 0),
                    new GradientAlphaKey(alpha, holdUntil),
                    new GradientAlphaKey(0, 1),
                }
            );
            return g;
        }

        // ---------------------------------------------------------------- textures

        /// <summary>Paints a texture from a function giving each pixel's distance (in pixels)
        /// inside the shape (negative outside): white fill, near-black outline, smooth edges.</summary>
        static Texture2D Shape(
            int size,
            string name,
            System.Func<Vector2, float> inside,
            float outline,
            System.Func<Vector2, float> shade = null
        )
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = name,
            };
            var pixels = new Color32[size * size];
            var ink = UiPaint.Outline;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + .5f, y + .5f);
                float d = inside(p);
                float alpha = Mathf.Clamp01(d + .5f);
                float fill = Mathf.Clamp01(d - outline + .5f);
                float light = shade != null ? shade(p) : 1;
                var c = Color.Lerp(ink, new Color(light, light, light), fill);
                c.a = alpha;
                pixels[y * size + x] = c;
            }
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        static float Circle(Vector2 p, int size, float radius)
        {
            return radius - (p - new Vector2(size * .5f, size * .5f)).magnitude;
        }

        /// <summary>The flash: a plain white disc (tinted when emitted), no outline.</summary>
        static Texture2D Disc(int size)
        {
            return Shape(size, "Cartoon flash", p => Circle(p, size, size * .47f), 0);
        }

        /// <summary>A spark: a round dot with a thin outline; stretched along its path it
        /// becomes a streak.</summary>
        static Texture2D Dot(int size)
        {
            return Shape(size, "Cartoon spark", p => Circle(p, size, size * .44f), size * .09f);
        }

        static Texture2D Ring(int size)
        {
            float outer = size * .47f;
            float width = size * .1f;
            var centre = new Vector2(size * .5f, size * .5f);
            return Shape(
                size,
                "Cartoon ring",
                p =>
                {
                    float d = (p - centre).magnitude;
                    return Mathf.Min(outer - d, d - (outer - width));
                },
                0
            );
        }

        static Texture2D Chip(int size)
        {
            float half = size * .4f;
            float corner = size * .12f;
            var centre = new Vector2(size * .5f, size * .5f);
            return Shape(
                size,
                "Cartoon chip",
                p =>
                {
                    Vector2 q = p - centre;
                    q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - Vector2.one * (half - corner);
                    float outside = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude;
                    return -(outside + Mathf.Min(Mathf.Max(q.x, q.y), 0) - corner);
                },
                size * .1f
            );
        }

        /// <summary>A round cartoon smoke puff: white, a soft blue-grey shade on its lower side
        /// and a thin, light outline (smoke is softer than the solid things).</summary>
        static Texture2D Puff(int size)
        {
            var centre = new Vector2(size * .5f, size * .5f);
            float radius = size * .46f;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "Cartoon puff",
            };
            var pixels = new Color32[size * size];
            var edge = new Color(.62f, .68f, .78f);
            var shadow = new Color(.8f, .84f, .91f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + .5f, y + .5f);
                float d = radius - (p - centre).magnitude;
                float alpha = Mathf.Clamp01(d + .5f);
                // The shade: a circle offset up-left leaves a crescent on the lower right.
                float lit =
                    radius * .92f - (p - centre - new Vector2(-.12f, .14f) * size).magnitude;
                var c = Color.Lerp(shadow, Color.white, Mathf.Clamp01(lit * .25f + .5f));
                c = Color.Lerp(edge, c, Mathf.Clamp01(d - size * .035f + .5f));
                c.a = alpha;
                pixels[y * size + x] = c;
            }
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        // ---------------------------------------------------------------- effects

        /// <summary>Impact: the flash, ring and dust poof at <paramref name="point"/>, and sparks
        /// and car pieces thrown out, mostly along <paramref name="away"/> (the side the player's
        /// car is pushed to) and upward.</summary>
        public void Impact(Vector3 point, Vector3 away)
        {
            // Above the cars and a little towards the camera, so the cars never hide it.
            var at = point + new Vector3(0, .9f, -.6f);
            var p = new ParticleSystem.EmitParams { position = at };
            p.startColor = Color.white;
            flash.Emit(p, 1);
            ring.Emit(new ParticleSystem.EmitParams { position = at }, 1);
            // The poof: puffs blown out round the hit, more of them to the side the car goes.
            Vector3 local = road.InverseTransformPoint(transform.TransformPoint(point));
            var d = new ParticleSystem.EmitParams();
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2 + Random.Range(-.2f, .2f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                d.position = local + dir * .3f + Vector3.up * Random.Range(-.1f, .25f);
                d.velocity = dir * Random.Range(4f, 6.5f) + away * 1.5f + Vector3.up * 1.2f;
                dust.Emit(d, 1);
            }
            Emit(sparks, point, 34, away * 4.5f + Vector3.up * 3.2f, 6.5f);
            Emit(debris, point, 14, away * 2.5f + Vector3.up * 3.5f, 3.5f);
        }

        /// <summary>How dark it is (0 day, 1 night): at night the smoke and car pieces are tinted
        /// to the dark blue of the scene instead of glowing white. The flash and sparks stay
        /// bright.</summary>
        public void SetNight(float night)
        {
            var tint = Color.Lerp(Color.white, new Color(.42f, .48f, .62f), night);
            puffMaterial.color = tint;
            engineMaterial.color = Color.Lerp(Color.white, new Color(.5f, .55f, .68f), night);
            chipMaterial.color = Color.Lerp(Color.white, new Color(.6f, .64f, .75f), night);
        }

        /// <summary>Tyre smoke at <paramref name="point"/>, <paramref name="perSecond"/> a second.</summary>
        public void Smoke(Vector3 point, float perSecond, float dt)
        {
            smokeCarry += perSecond * dt;
            // Puffs come in small clusters, like cartoon smoke clouds.
            while (smokeCarry >= 1)
            {
                smokeCarry -= 1;
                Emit(smoke, point, 2, Vector3.up * .7f, .9f);
            }
        }

        /// <summary>Engine smoke from the bonnet at <paramref name="bonnet"/>, starting at
        /// <paramref name="time"/> 0 and building up over the first moment.</summary>
        public void EngineSmoke(Vector3 bonnet, float time, float dt)
        {
            if (time <= 0)
                return;
            engineCarry += Mathf.Lerp(4, 11, Mathf.Clamp01(time * 2)) * dt;
            var p = new ParticleSystem.EmitParams();
            while (engineCarry >= 1)
            {
                engineCarry -= 1;
                p.position = bonnet + new Vector3(Random.Range(-.3f, .3f), 0, Random.Range(-.25f, .25f));
                p.velocity = new Vector3(Random.Range(-.25f, .25f), Random.Range(1.1f, 1.6f), Random.Range(-.3f, .1f));
                engine.Emit(p, 1);
            }
        }

        void Emit(ParticleSystem ps, Vector3 point, int count, Vector3 bias, float spread)
        {
            // Smoke is simulated in road space; convert the parent-space point into it.
            Vector3 local =
                ps == smoke ? road.InverseTransformPoint(transform.TransformPoint(point)) : point;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = local + Random.insideUnitSphere * .25f;
                p.velocity = bias + Random.insideUnitSphere * spread;
                ps.Emit(p, 1);
            }
        }

        /// <summary>How far the road has slid back since the crash (metres) and the slow-motion factor.</summary>
        public void Follow(float roadTravel, float speed)
        {
            road.localPosition = new Vector3(0, 0, -roadTravel);
            foreach (var ps in all)
            {
                var main = ps.main;
                main.simulationSpeed = speed;
            }
        }

        public void Clear()
        {
            smokeCarry = engineCarry = 0;
            foreach (var ps in all)
            {
                ps.Clear(true);
                ps.Play();
            }
            road.localPosition = Vector3.zero;
        }

        void OnDestroy()
        {
            foreach (
                Object o in new Object[]
                {
                    flashMaterial,
                    ringMaterial,
                    sparkMaterial,
                    chipMaterial,
                    puffMaterial,
                    engineMaterial,
                    disc,
                    ringTexture,
                    dot,
                    chip,
                    puff,
                }
            )
                if (o != null)
                    Destroy(o);
        }
    }
}
