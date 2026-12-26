using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadSway
{
    /// <summary>The player's car and the traffic fleet. The models are made by
    /// Tools/make_cars.py (three files per vehicle: the car, a simple far version and an outline
    /// hull); this file gives them their paint, glass and lamps, the dark cartoon outline, and
    /// the switch to the simple version in the distance.</summary>
    public sealed partial class HighwayWorld
    {
        /// <summary>The traffic models, in the order the car pool uses them.</summary>
        static readonly string[] FleetNames =
        {
            "Taxi",
            "SUV",
            "Hatchback",
            "Pickup",
            "Sedan",
            "Delivery",
            "Semi",
            "Van",
            "Bus",
            "Sport",
        };

        /// <summary>Which models are heavy vehicles (trucks and the bus): they are rarer in the
        /// traffic and change lanes more slowly.</summary>
        static readonly bool[] FleetHeavy =
        {
            false,
            false,
            false,
            false,
            false,
            true,
            true,
            false,
            true,
            false,
        };

        /// <summary>Width and length (metres) of each traffic model's body, the same numbers as
        /// SIZES in Tools/make_cars.py. (The player's car is 1.9 m wide and 4.45 m long.)</summary>
        static readonly Vector2[] FleetSize =
        {
            new Vector2(1.9f, 4.6f),
            new Vector2(2.0f, 4.7f),
            new Vector2(1.86f, 3.95f),
            new Vector2(2.04f, 5.3f),
            new Vector2(1.9f, 4.6f),
            new Vector2(2.4f, 6.6f),
            new Vector2(2.6f, 13.0f),
            new Vector2(1.96f, 4.9f),
            new Vector2(2.54f, 11.0f),
            new Vector2(1.88f, 4.35f),
        };

        // The fleet's paints: vivid, like the UI. No yellow: that is the player's colour.
        static readonly Color Orange = new Color(1f, .42f, 0);
        static readonly Color Red = new Color(.9f, .04f, .05f);
        static readonly Color Blue = new Color(.02f, .36f, 1f);
        static readonly Color Green = new Color(.1f, .68f, .16f);
        static readonly Color White = new Color(.95f, .96f, .98f);
        static readonly Color Teal = new Color(0, .62f, .66f);
        static readonly Color Purple = new Color(.46f, .2f, .9f);
        static readonly Color Silver = new Color(.5f, .55f, .62f);

        /// <summary>The colours each traffic model comes in (same order as FleetNames).</summary>
        static readonly Color[][] FleetPaints =
        {
            new[] { Orange },
            new[] { Red, White, Teal },
            new[] { Blue, Green, Purple },
            new[] { Green, Silver, Red },
            new[] { White, Blue, Red, Purple },
            new[] { White, Blue, Orange },
            new[] { Red, Blue, White },
            new[] { White, Teal, Silver, Orange },
            new[] { Red, Green, Blue, Teal },
            new[] { Red, Purple, White, Blue, Green },
        };

        readonly Dictionary<Color, Material> fleetPaint = new Dictionary<Color, Material>();

        /// <summary>The red of the rear lamps, and the brighter red they switch to when braking.</summary>
        public Material TailLamp
        {
            get { return tail; }
        }
        public Material BrakeLamp { get; private set; }

        public Transform BuildPlayer()
        {
            var root = new GameObject("Player / Apex GT").transform;
            root.SetParent(transform.parent, false);
            var visual = Model("PlayerCar/Apex", root, Paint, PlayerOutlineWidth);
            visual.name = "Apex GT";
            AttachHeadlights(root);
            SetLayer(root.gameObject, PlayerLayer);
            return root;
        }

        /// <summary>Builds traffic car number <paramref name="index"/> of the pool. The models
        /// repeat in order and the colour changes each time round, so the pool holds every model
        /// in several colours. <paramref name="look"/> is the same for cars that look the same.</summary>
        public GameObject BuildTraffic(
            int index,
            out Vector2 dimensions,
            out int look,
            out bool heavy
        )
        {
            int model = index % FleetNames.Length;
            heavy = FleetHeavy[model];
            var colours = FleetPaints[model];
            int colour = index / FleetNames.Length % colours.Length;
            look = model * 10 + colour;
            dimensions = FleetSize[model];
            var root = new GameObject("Traffic " + FleetNames[model]);
            root.transform.SetParent(transform.parent, false);
            var visual = Model(
                "TrafficCars/" + FleetNames[model],
                root.transform,
                FleetPaint(colours[colour]),
                TrafficOutlineWidth
            );
            // Far away the simple version is shown, without the outline.
            var far = Part("TrafficCars/" + FleetNames[model] + "_Far", visual.transform);
            if (far != null)
            {
                Dress(far, FleetPaint(colours[colour]), false);
                var near = new List<Renderer>();
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                    if (
                        !renderer.transform.IsChildOf(far.transform)
                        && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly
                    )
                        near.Add(renderer);
                var group = visual.AddComponent<LODGroup>();
                group.SetLODs(
                    new[]
                    {
                        // Far out in the haze, so the change is hard to notice.
                        new LOD(LightweightRendering ? .035f : .03f, near.ToArray()),
                        new LOD(.002f, far.GetComponentsInChildren<Renderer>()),
                    }
                );
                group.RecalculateBounds();
                // The change fades instead of popping as a car comes closer.
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
            }
            SetLayer(root, TrafficLayer);
            root.SetActive(false);
            return root;
        }

        /// <summary>One paint material per colour, shared by every car in that colour.</summary>
        Material FleetPaint(Color colour)
        {
            if (fleetPaint.TryGetValue(colour, out var paint))
                return paint;
            paint = Mat("Traffic enamel " + fleetPaint.Count, colour, .86f);
            paint.SetFloat("_Metallic", .08f);
            paint.SetFloat("_Bounce", .22f);
            paint.SetFloat("_ClearCoat", .85f);
            paint.SetFloat("_BodyOcclusion", .55f);
            paint.SetFloat("_NightFill", .12f);
            fleetPaint[colour] = paint;
            return paint;
        }

        // Outline widths (metres).
        const float PlayerOutlineWidth = .04f;
        const float TrafficOutlineWidth = .045f;
        static Material playerOutline;
        static Material trafficOutline;

        /// <summary>Puts a car model under <paramref name="parent"/>: the car itself with its
        /// paint, its dark cartoon outline and its shadow.</summary>
        GameObject Model(string path, Transform parent, Material paint, float outlineWidth)
        {
            var visual = Part(path, parent);
            if (visual == null)
                throw new System.InvalidOperationException(
                    "Missing car model: " + path + ". Run Tools/make_cars.py."
                );
            // Phones draw the shadow from the simple version of the car instead (far cheaper).
            Dress(visual, paint, !LightweightRendering);
            if (LightweightRendering)
            {
                var shadow = Part(path + "_Far", visual.transform);
                if (shadow != null)
                    foreach (var renderer in shadow.GetComponentsInChildren<Renderer>())
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        renderer.receiveShadows = false;
                    }
            }
            // The outline: a smooth hull of the car, drawn slightly bigger and dark behind it
            // (shader RoadSway/CarOutline), in the same near-black as the UI's outlines.
            var hull = Part(path + "_Outline", visual.transform);
            if (hull != null)
                foreach (var renderer in hull.GetComponentsInChildren<Renderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = OutlineMaterial(outlineWidth);
                    renderer.sharedMaterials = slots;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            return visual;
        }

        /// <summary>Loads one model file from Resources and places it under <paramref name="parent"/>.</summary>
        static GameObject Part(string path, Transform parent)
        {
            var asset = Resources.Load<GameObject>(path);
            if (asset == null)
                return null;
            var part = Instantiate(asset, parent);
            part.name = asset.name;
            return part;
        }

        /// <summary>Replaces a model's placeholder materials with the game's paint, glass, lamps...</summary>
        void Dress(GameObject model, Material paint, bool castShadows)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = Finish(slots[i], paint);
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = castShadows
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
                // Cars do not receive shadows: the shadow comes from a simpler copy of the car,
                // which made dark bands appear on the car itself. (Cartoon cars stay clean.)
                renderer.receiveShadows = false;
            }
        }

        static Material OutlineMaterial(float width)
        {
            bool player = width == PlayerOutlineWidth;
            var material = player ? playerOutline : trafficOutline;
            if (material != null)
                return material;
            material = new Material(Shader.Find("RoadSway/CarOutline"))
            {
                name = player ? "Player car outline" : "Traffic outline",
                color = UiPaint.Outline,
            };
            material.SetFloat("_Width", width);
            if (player)
                playerOutline = material;
            else
                trafficOutline = material;
            return material;
        }

        /// <summary>The game's material for a part of a car model, chosen by the name the model
        /// file gives that part (see Tools/make_cars.py).</summary>
        Material Finish(Material source, Material paint)
        {
            if (source == null)
                return paint;
            string n = source.name;
            if (n.Contains("Paint"))
                return paint;
            if (n.Contains("Trim"))
                return trim;
            if (n.Contains("Glass"))
                return glass;
            if (n.Contains("Rubber"))
                return rubber;
            if (n.Contains("Dark"))
                return dark;
            if (n.Contains("Tail"))
                return tail;
            if (n.Contains("Lamp"))
                return headlamp;
            if (n.Contains("Alloy"))
                return alloy;
            if (n.Contains("Amber"))
                return amber;
            return source;
        }
    }
}
