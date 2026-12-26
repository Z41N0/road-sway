using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>The gold slanted badge behind the distance number at the top left of the screen.</summary>
    public sealed class DistanceBadge : VisualElement
    {
        public DistanceBadge()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("hud-readings");
            generateVisualContent += Draw;
            // Redraw the slanted plate whenever the reading widens or narrows it.
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext context)
        {
            float w = layout.width;
            float h = layout.height;
            if (w < 2 || h < 2)
                return;
            // The same gold plate and outline as Play and the title's SWAY.
            UiPaint.GoldPlate(context, new Rect(0, 0, w, h), true);
        }
    }
}
