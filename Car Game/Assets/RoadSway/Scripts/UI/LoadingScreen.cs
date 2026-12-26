using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>The boot screen shown while the highway and the cars are built: the game logo
    /// and a loading bar in the game's button style (a dark slanted plate that fills with the
    /// gold gradient). It fades into the menu when loading is done.</summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        static readonly Color Navy = new Color(24 / 255f, 27 / 255f, 34 / 255f); // dark asphalt, like the panels
        PanelSettings settings;
        VisualElement root;
        LoadingBar bar;
        VisualElement statusStrip;
        float lastInsetCheck;
        float shown;
        float target;

        public static LoadingScreen Create()
        {
            var screen = new GameObject("Loading screen").AddComponent<LoadingScreen>();
            screen.Build();
            return screen;
        }

        void Build()
        {
            var template = Resources.Load<PanelSettings>("GamePanel");
            settings =
                template != null
                    ? Instantiate(template)
                    : ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(720, 1280);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = .5f;
            settings.sortingOrder = 100;
            if (settings.themeStyleSheet == null)
                settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("GameTheme");
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = settings;

            root = document.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.backgroundColor = Navy;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;

            // The game logo (the app icon art).
            var logo = new VisualElement();
            logo.style.width = 340;
            logo.style.height = 340;
            var mark = Resources.Load<Texture2D>("Branding/LogoMark");
            if (mark != null)
                logo.style.backgroundImage = new StyleBackground(mark);
            root.Add(logo);

            // The loading bar.
            bar = new LoadingBar();
            bar.style.width = 440;
            bar.style.height = 38;
            bar.style.marginTop = 72;
            root.Add(bar);

            // Black band over the notch and status bar, like in the game.
            statusStrip = new VisualElement();
            statusStrip.style.position = Position.Absolute;
            statusStrip.style.left = 0;
            statusStrip.style.right = 0;
            statusStrip.style.top = 0;
            statusStrip.style.backgroundColor = Color.black;
            root.Add(statusStrip);
            ShowStatusStrip();
        }

        void ShowStatusStrip()
        {
            ScreenInsets.Refresh();
            statusStrip.style.height = Length.Percent(ScreenInsets.TopShare * 100);
        }

        /// <summary>Loading progress, 0..1. The bar eases toward it.</summary>
        public float Progress
        {
            set { target = Mathf.Clamp01(value); }
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.5f);
            if (bar != null)
                bar.SetProgress(shown);
            if (statusStrip != null && Time.unscaledTime - lastInsetCheck > .5f)
            {
                lastInsetCheck = Time.unscaledTime;
                ShowStatusStrip();
            }
        }

        /// <summary>Completes the bar, fades out and removes the screen.</summary>
        public IEnumerator Finish()
        {
            target = 1;
            while (shown < .999f)
                yield return null;
            for (float t = 0; t < .35f; t += Time.unscaledDeltaTime)
            {
                root.style.opacity = 1 - t / .35f;
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (settings != null)
                Destroy(settings);
        }
    }

    /// <summary>The loading bar: a dark slanted plate with the dark outline, filled from the left
    /// with the gold gradient as loading goes on.</summary>
    public sealed class LoadingBar : VisualElement
    {
        float progress;

        public LoadingBar()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void SetProgress(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Abs(value - progress) < .001f)
                return;
            progress = value;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width < 2 || height < 2)
                return;
            var outer = new Rect(0, 0, width, height);
            UiPaint.DarkSlant(context, outer);

            // The gold part sits inside the outline, with a small gap.
            float inset = UiPaint.OutlineWidth + 3;
            var inside = Rect.MinMaxRect(inset, inset, width - inset, height - inset);
            float lean = 12 * inside.height / height;
            float filled = inside.width * progress;
            if (filled < lean * 2)
                return; // too short to draw a clean slanted shape yet
            UiPaint.GoldSlantFill(
                context,
                new Rect(inside.x, inside.y, filled, inside.height),
                lean
            );
        }
    }
}
