using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>A menu button: a yellow slanted plate for the main action, a concrete-grey rounded plate for the others.</summary>
    public sealed class RaceButton : Button
    {
        readonly bool primary;
        readonly Label caption;
        ToggleSwitch toggle;
        public new string text
        {
            get { return caption.text; }
            set { caption.text = value; }
        }

        /// <summary>Turns the button into a settings row with an ON/OFF switch on the right.</summary>
        public void SetToggle(bool on)
        {
            if (toggle == null)
            {
                toggle = new ToggleSwitch();
                Add(toggle);
                AddToClassList("state-button");
            }
            toggle.On = on;
        }

        public RaceButton(System.Action action, bool gold = false)
            : base(action)
        {
            primary = gold;
            AddToClassList("race-button");
            caption = new Label { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("button-caption");
            Add(caption);
            generateVisualContent += Draw;
            RegisterCallback<PointerEnterEvent>(_ =>
            {
                hovered = true;
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerLeaveEvent>(_ =>
            {
                hovered = false;
                MarkDirtyRepaint();
            });
            RegisterCallback<FocusInEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<FocusOutEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 2 || h < 2)
                return;
            bool lit = hovered || focusController?.focusedElement == this;
            var rect = new Rect(0, 0, w, h);
            if (primary)
                UiPaint.GoldPlate(context, rect, true, lit);
            else
                UiPaint.DarkPlate(context, rect, ClassListContains("icon-button") ? 10 : 12, lit);
        }

        bool hovered;
    }

    /// <summary>The ON/OFF switch of a settings row, shaped like the slanted buttons: a yellow
    /// track with the light knob on the right when on, an asphalt track with the knob on the left
    /// when off.</summary>
    public sealed class ToggleSwitch : VisualElement
    {
        bool on;

        public ToggleSwitch()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("toggle-switch");
            generateVisualContent += Draw;
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value)
                    return;
                on = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 8 || h < 8)
                return;
            if (on)
                UiPaint.GoldPlate(context, new Rect(0, 0, w, h), true);
            else
                UiPaint.DarkSlant(context, new Rect(0, 0, w, h));
            float inset = UiPaint.OutlineWidth + 3;
            float knobHeight = h - inset * 2 - UiPaint.LipHeight(h);
            float knobWidth = knobHeight * 1.25f;
            float x = on ? w - inset - knobWidth - 4 : inset + 4;
            UiPaint.LightPlate(context, new Rect(x, inset, knobWidth, knobHeight));
        }
    }

    /// <summary>The white pause symbol drawn on the pause button.</summary>
    public sealed class RoadIcon : VisualElement
    {
        readonly string kind;

        public RoadIcon(string value)
        {
            kind = value;
            pickingMode = PickingMode.Ignore;
            AddToClassList("road-icon");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float w = contentRect.width;
            float h = contentRect.height;
            p.strokeColor = new Color(1, .81f, .1f);
            p.fillColor = p.strokeColor;
            p.lineWidth = 3;
            if (parent != null && parent.name == "play")
                p.strokeColor = p.fillColor = new Color(.05f, .08f, .12f);
            System.Action<float, float, float, float> line = (a, b, c, d) =>
            {
                p.BeginPath();
                p.MoveTo(new Vector2(a * w, b * h));
                p.LineTo(new Vector2(c * w, d * h));
                p.Stroke();
            };
            if (kind == "play")
            {
                p.BeginPath();
                p.MoveTo(new Vector2(.32f * w, .18f * h));
                p.LineTo(new Vector2(.8f * w, .5f * h));
                p.LineTo(new Vector2(.32f * w, .82f * h));
                p.ClosePath();
                p.Fill();
                return;
            }
            if (kind == "pause")
            {
                p.strokeColor = Color.white;
                p.lineWidth = 3.2f;
                line(.32f, .18f, .32f, .82f);
                line(.68f, .18f, .68f, .82f);
                return;
            }
            if (kind == "settings")
            {
                p.strokeColor = Color.white;
                p.lineWidth = 3;
                for (int i = 0; i < 3; i++)
                {
                    float y = .23f + i * .27f;
                    line(.12f, y, .88f, y);
                    float x = i == 1 ? .65f : .35f;
                    line(x, y - .11f, x, y + .11f);
                }
                return;
            }
        }
    }
}
