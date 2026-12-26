using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>The tilt lesson's icon, in the style of the pause and settings buttons: a navy
    /// rounded badge with a white line-drawn phone that rocks to one side and back.</summary>
    public sealed class TiltPhoneIcon : VisualElement
    {
        static readonly Color Line = Color.white;
        readonly VisualElement glyph;
        float opacity = 1;
        float amount;
        int direction = 1;

        public TiltPhoneIcon()
        {
            name = "tutorial-tilt";
            pickingMode = PickingMode.Ignore;
            AddToClassList("tilt-phone");
            generateVisualContent += DrawBadge;
            glyph = new VisualElement
            {
                name = "tutorial-tilt-phone",
                pickingMode = PickingMode.Ignore,
            };
            glyph.AddToClassList("tilt-phone-glyph");
            glyph.generateVisualContent += DrawPhone;
            Add(glyph);
        }

        /// <summary>Rocks toward <paramref name="direction"/>: tilt, hold, return, every 1.6 s.</summary>
        public void Animate(float time, int direction)
        {
            this.direction = direction < 0 ? -1 : 1;
            float t = Mathf.Repeat(time, 1.6f);
            amount =
                t < .55f ? Mathf.SmoothStep(0, 1, t / .55f)
                : t < 1.05f ? 1
                : Mathf.SmoothStep(1, 0, (t - 1.05f) / .5f);
            glyph.style.rotate = new Rotate(
                new Angle(26 * amount * this.direction, AngleUnit.Degree)
            );
            opacity = Mathf.Clamp01(time * 3);
            style.opacity = opacity;
            MarkDirtyRepaint();
        }

        void DrawBadge(MeshGenerationContext context)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 2 || h < 2)
                return;
            UiPaint.DarkPlate(context, new Rect(0, 0, w, h), 14);
        }

        void DrawPhone(MeshGenerationContext context)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 2 || h < 2)
                return;
            var p = context.painter2D;
            // Centred on the badge's face (above its darker bottom edge) and sized with the badge.
            float faceCentre = (h - UiPaint.LipHeight(h)) * .5f;
            float bodyWidth = w * .27f;
            float bodyHeight = h * .5f;
            var body = new Rect(
                w * .5f - bodyWidth * .5f,
                faceCentre - bodyHeight * .5f,
                bodyWidth,
                bodyHeight
            );
            float unit = w / 132;
            p.strokeColor = Line;
            p.lineWidth = 3.2f * unit;
            p.lineCap = LineCap.Round;
            RoundRect(p, body, 8 * unit);
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(body.center.x - 7 * unit, body.yMin + 7 * unit));
            p.LineTo(new Vector2(body.center.x + 7 * unit, body.yMin + 7 * unit));
            p.Stroke();
            p.fillColor = Line;
            p.BeginPath();
            p.Arc(
                new Vector2(body.center.x, body.yMax - 8 * unit),
                3 * unit,
                new Angle(0),
                new Angle(360, AngleUnit.Degree)
            );
            p.Fill();
        }

        static void RoundRect(Painter2D p, Rect r, float radius)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), radius);
            p.ClosePath();
        }
    }
}
