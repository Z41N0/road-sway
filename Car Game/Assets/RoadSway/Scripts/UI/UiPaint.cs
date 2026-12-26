using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>The one look shared by every menu and HUD element, in the colours of the game
    /// world: a thick near-black outline (like the cartoon outline on the cars) around either the
    /// player car's yellow (play button, distance badge, a switch that is on) or the greys of the
    /// highway: dark asphalt grey for the other buttons and the panels. Like the cel-shaded
    /// models, the plates are matte with a hard-edged highlight band (no glossy shine). Shapes are
    /// filled as gradient meshes, outline first, so they read as solid plates.</summary>
    public static class UiPaint
    {
        // The cars' cartoon outline and black trim.
        public static readonly Color Outline = new Color(.03f, .04f, .05f);

        // The player car's paint: yellow on top running into orange underneath.
        public static readonly Color GoldTop = new Color(.96f, .86f, .24f);
        public static readonly Color GoldMid = new Color(.94f, .7f, .14f);
        public static readonly Color GoldBottom = new Color(.92f, .52f, .08f);

        // Asphalt grey (the secondary buttons, the pause button and the tilt hint card): dark
        // enough for the white captions to read clearly.
        public static readonly Color DarkTop = new Color(.25f, .27f, .32f);
        public static readonly Color DarkMid = new Color(.19f, .21f, .25f);
        public static readonly Color DarkBottom = new Color(.14f, .155f, .19f);

        // Near-black trim (a switch that is off, the empty loading bar).
        public static readonly Color DeepTop = new Color(.1f, .11f, .135f);
        public static readonly Color DeepBottom = new Color(.06f, .065f, .08f);
        public const float OutlineWidth = 4;

        // Panels (pause, settings, results, leaderboard) are darker than the buttons so the
        // buttons stand out; lists and score boxes sit in near-black wells like the car's trim.
        public static readonly Color PanelRim = new Color(.3f, .32f, .37f);
        public static readonly Color PanelTop = new Color(.13f, .14f, .17f);
        public static readonly Color PanelBottom = new Color(.085f, .09f, .11f);
        public static readonly Color WellTop = new Color(.035f, .04f, .05f);
        public static readonly Color WellBottom = new Color(.055f, .06f, .075f);

        /// <summary>The forward-slanted plate (Play, distance badge): a parallelogram leaning
        /// right by <paramref name="lean"/> pixels, with softly rounded corners.</summary>
        public static List<Vector2> Slant(Rect r, float lean = 12)
        {
            var corners = new[]
            {
                new Vector2(r.xMin + lean, r.yMin),
                new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax - lean, r.yMax),
                new Vector2(r.xMin, r.yMax),
            };
            return Rounded(corners, Mathf.Min(9, r.height * .2f));
        }

        /// <summary>A convex polygon (clockwise on screen) with each corner rounded off.</summary>
        static List<Vector2> Rounded(Vector2[] corners, float cut)
        {
            var p = new List<Vector2>(corners.Length * 7);
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 corner = corners[i];
                Vector2 before = corners[(i + corners.Length - 1) % corners.Length];
                Vector2 after = corners[(i + 1) % corners.Length];
                Vector2 start = corner + (before - corner).normalized * cut;
                Vector2 end = corner + (after - corner).normalized * cut;
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    p.Add((1 - t) * (1 - t) * start + 2 * (1 - t) * t * corner + t * t * end);
                }
            }
            return p;
        }

        /// <summary>A rounded rectangle.</summary>
        public static List<Vector2> Round(Rect r, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f);
            var p = new List<Vector2>(40);
            Corner(p, new Vector2(r.xMax - radius, r.yMin + radius), radius, -90);
            Corner(p, new Vector2(r.xMax - radius, r.yMax - radius), radius, 0);
            Corner(p, new Vector2(r.xMin + radius, r.yMax - radius), radius, 90);
            Corner(p, new Vector2(r.xMin + radius, r.yMin + radius), radius, 180);
            return p;
        }

        static void Corner(List<Vector2> p, Vector2 centre, float radius, float start)
        {
            for (int i = 0; i <= 6; i++)
            {
                float a = (start + 90f * i / 6) * Mathf.Deg2Rad;
                p.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        /// <summary>Gold plate: outline, then the yellow-to-gold gradient inside it.</summary>
        public static void GoldPlate(
            MeshGenerationContext context,
            Rect r,
            bool slanted,
            bool highlight = false
        )
        {
            Plate(
                context,
                r,
                slanted,
                highlight ? Color.Lerp(GoldTop, Color.white, .25f) : GoldTop,
                GoldMid,
                highlight ? Color.Lerp(GoldBottom, GoldMid, .5f) : GoldBottom,
                12
            );
        }

        /// <summary>Grey plate: outline, then the concrete-grey gradient (lighter when hovered).</summary>
        public static void DarkPlate(
            MeshGenerationContext context,
            Rect r,
            float radius,
            bool highlight = false
        )
        {
            var top = highlight ? Color.Lerp(DarkTop, Color.white, .15f) : DarkTop;
            var mid = highlight ? Color.Lerp(DarkMid, Color.white, .1f) : DarkMid;
            var bottom = highlight ? Color.Lerp(DarkBottom, Color.white, .06f) : DarkBottom;
            Plate(context, r, false, top, mid, bottom, radius);
        }

        /// <summary>Asphalt slanted plate with the outline (a switch that is off, the empty
        /// loading bar).</summary>
        public static void DarkSlant(MeshGenerationContext context, Rect r)
        {
            Plate(context, r, true, DeepTop, Color.Lerp(DeepTop, DeepBottom, .55f), DeepBottom, 0);
        }

        /// <summary>Light slanted plate with the outline (the knob of a settings switch).</summary>
        public static void LightPlate(MeshGenerationContext context, Rect r)
        {
            Plate(
                context,
                r,
                true,
                Color.white,
                new Color(.93f, .94f, .96f),
                new Color(.8f, .83f, .87f),
                0
            );
        }

        /// <summary>Gold slanted fill without an outline (the part of the loading bar that is done).</summary>
        public static void GoldSlantFill(MeshGenerationContext context, Rect r, float lean)
        {
            Fan(context, Slant(r, lean), r, GoldTop, GoldMid, GoldBottom);
        }

        /// <summary>A panel card: thick near-black outline, a thin lighter rim, then the asphalt
        /// grey gradient face. Same outline as every button, so the card and its buttons match.</summary>
        public static void Panel(MeshGenerationContext context, Rect r)
        {
            const float outline = 5;
            const float radius = 22;
            Fan(context, Round(r, radius), r, Outline, Outline, Outline);
            var rim = Inset(r, outline);
            Fan(context, Round(rim, radius - outline), rim, PanelRim, PanelTop, PanelBottom);
            var face = Inset(rim, 2);
            Fan(
                context,
                Round(face, radius - outline - 2),
                face,
                PanelTop,
                Color.Lerp(PanelTop, PanelBottom, .5f),
                PanelBottom
            );
        }

        /// <summary>A darker asphalt sunken box inside a panel (the leaderboard list, the score rows).</summary>
        public static void Well(MeshGenerationContext context, Rect r)
        {
            Fan(
                context,
                Round(r, 12),
                r,
                WellTop,
                Color.Lerp(WellTop, WellBottom, .4f),
                WellBottom
            );
        }

        /// <summary>The short gold slanted stripe under a panel's title.</summary>
        public static void TitleAccent(MeshGenerationContext context, Rect r)
        {
            Fan(context, Slant(r, r.height), r, Outline, Outline, Outline);
            var inner = Inset(r, 2);
            Fan(context, Slant(inner, inner.height), inner, GoldTop, GoldMid, GoldBottom);
        }

        static Rect Inset(Rect r, float by)
        {
            return Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by);
        }

        /// <summary>Height of the darker bottom edge ("lip") of a plate <paramref name="height"/> tall.</summary>
        public static float LipHeight(float height)
        {
            return Mathf.Clamp((height - OutlineWidth * 2) * .1f, 3, 7);
        }

        static void Plate(
            MeshGenerationContext context,
            Rect r,
            bool slanted,
            Color top,
            Color mid,
            Color bottom,
            float radius
        )
        {
            var outer = slanted ? Slant(r) : Round(r, radius);
            var inner = Rect.MinMaxRect(
                r.xMin + OutlineWidth,
                r.yMin + OutlineWidth,
                r.xMax - OutlineWidth,
                r.yMax - OutlineWidth
            );
            var fill = slanted
                ? Slant(inner, 12 * inner.height / Mathf.Max(1, r.height))
                : Round(inner, Mathf.Max(2, radius - OutlineWidth * .6f));
            Fan(context, outer, r, Outline, Outline, Outline);

            // A chunky toy-like button: a darker "lip" along the bottom gives it depth, the matte
            // face sits on top of it, and a hard-edged lighter band along the top edge is the
            // cel-shaded highlight (the same toon lighting as the cars, no glossy shine).
            float lip = LipHeight(r.height);
            var lipColor = Color.Lerp(bottom, Outline, .45f);
            Fan(context, fill, inner, lipColor, lipColor, lipColor);
            var face = Rect.MinMaxRect(inner.xMin, inner.yMin, inner.xMax, inner.yMax - lip);
            var faceShape = slanted
                ? Slant(face, 12 * face.height / Mathf.Max(1, r.height))
                : Round(face, Mathf.Max(2, radius - OutlineWidth * .6f));
            Fan(context, faceShape, face, top, mid, bottom);
            if (face.height < 30 || face.width < 40)
                return;
            float band = Mathf.Clamp(face.height * .16f, 4, 10);
            var highlight = Color.Lerp(top, Color.white, top.grayscale > .5f ? .45f : .12f);
            var strip = Rect.MinMaxRect(
                face.xMin + 6 + (slanted ? 10 : 0),
                face.yMin + 4,
                face.xMax - 6 - (slanted ? 4 : 0),
                face.yMin + 4 + band
            );
            Fan(context, Round(strip, band * .5f), strip, highlight, highlight, highlight);
        }

        /// <summary>Fills a convex outline as a triangle fan with a vertical three-stop gradient.</summary>
        static void Fan(
            MeshGenerationContext context,
            List<Vector2> points,
            Rect r,
            Color top,
            Color mid,
            Color bottom
        )
        {
            int n = points.Count;
            if (n < 3)
                return;
            var centre = Vector2.zero;
            foreach (var q in points)
                centre += q;
            centre /= n;
            var mesh = context.Allocate(n + 1, n * 3);
            mesh.SetNextVertex(
                new Vertex
                {
                    position = new Vector3(centre.x, centre.y, Vertex.nearZ),
                    tint = Shade(centre.y, r, top, mid, bottom),
                }
            );
            foreach (var q in points)
                mesh.SetNextVertex(
                    new Vertex
                    {
                        position = new Vector3(q.x, q.y, Vertex.nearZ),
                        tint = Shade(q.y, r, top, mid, bottom),
                    }
                );
            for (int i = 0; i < n; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(1 + i));
                mesh.SetNextIndex((ushort)(1 + (i + 1) % n));
            }
        }

        static Color Shade(float y, Rect r, Color top, Color mid, Color bottom)
        {
            float t = Mathf.Clamp01((y - r.yMin) / Mathf.Max(1, r.height));
            return t < .5f ? Color.Lerp(top, mid, t * 2) : Color.Lerp(mid, bottom, (t - .5f) * 2);
        }
    }
}
