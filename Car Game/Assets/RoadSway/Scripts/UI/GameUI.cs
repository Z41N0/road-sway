using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadSway
{
    /// <summary>All the screens: the menu, the driving HUD, the first-run tilt lesson, the pause card, the
    /// results card and the settings card. Built in code with UI Toolkit (style sheet: GameUI.uss).</summary>
    public sealed class GameUI : MonoBehaviour
    {
        RoadSwayGame game;
        VisualElement root;
        VisualElement menu;
        VisualElement hud;
        VisualElement pause;
        VisualElement results;
        VisualElement settingsCard;
        VisualElement tutorial;
        TiltPhoneIcon lessonPhone;
        bool lessonShown;
        float lessonStarted;
        Label distance;
        Label distanceUnit;
        Label resultBest;
        Label resultDistance;
        Label recordLabel;
        RaceButton sound;
        RaceButton music;
        RaceButton haptics;
        PanelSettings settings;
        Font gameFont;
        int previousWidth;
        int previousHeight;
        Rect previousSafe;
        public bool SettingsOpen { get; private set; }

        // The leaderboard panel (opened from the menu).
        VisualElement leaderboardCard;
        VisualElement boardList;
        Label boardMessage;
        Label boardBest;
        RaceButton boardAction;
        LeaderboardStatus boardStatus;
        int boardRequest;
        public bool LeaderboardOpen { get; private set; }

        // The home screen's buttons (hidden while a panel is open over them).
        VisualElement menuButtons;

        /// <summary>True while the settings or the leaderboard panel covers the screen.</summary>
        public bool PanelOpen
        {
            get { return SettingsOpen || LeaderboardOpen; }
        }

        // Black band over the notch and status bar (see ScreenInsets).
        VisualElement statusStrip;

        // The ROAD SWAY title image, always sized to its own proportions (never stretched).
        VisualElement titleLogo;
        float titleAspect = 1.375f;
        float lastInsetCheck;

        public void Build(RoadSwayGame owner, Font font)
        {
            game = owner;
            gameFont = font;
            settings = Instantiate(Resources.Load<PanelSettings>("GamePanel"));
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("GameTheme");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1;
            settings.sortingOrder = 20;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = settings;
            root = doc.rootVisualElement;
            root.name = "road-sway-ui";
            root.pickingMode = PickingMode.Ignore;
            UseGameFont(root);
            root.styleSheets.Add(Resources.Load<StyleSheet>("GameUI"));
            menu = Box(root, "menu-screen", "screen menu-screen");
            Box(menu, "menu-shade", "menu-shade");
            var brand = Box(menu, "menu-brand", "menu-brand");
            titleLogo = Box(brand, "brand-logo", "brand-logo");
            var title = Resources.Load<Texture2D>("Branding/TitleLogo");
            if (title != null)
            {
                titleLogo.style.backgroundImage = new StyleBackground(title);
                titleAspect = (float)title.width / title.height;
            }
            else
            {
                Text(brand, "ROAD", "brand-name");
                Text(brand, "SWAY", "brand-name brand-accent");
            }
            var content = Box(menu, "menu-content", "menu-content");
            menuButtons = content;
            var play = Action(content, "PLAY", "primary big-button", () => game.BeginRun(), true);
            play.name = "play";
            var leaderboardButton = Action(
                content,
                "LEADERBOARD",
                "secondary big-button menu-gap",
                OpenLeaderboard
            );
            leaderboardButton.name = "leaderboard-button";
            var settingsButton = Action(
                content,
                "SETTINGS",
                "secondary big-button menu-gap",
                OpenSettings
            );
            settingsButton.name = "settings-button";

            hud = Box(root, "hud", "screen");
            var top = Box(hud, "hud-top", "hud-top");
            var stack = new DistanceBadge { name = "hud-readings" };
            top.Add(stack);
            var distanceBox = Box(stack, "distance-box", "hud-stat hud-distance");
            var reading = Box(distanceBox, "distance-reading", "hud-reading");
            distance = Text(reading, "0", "hud-stat-value");
            distanceUnit = Text(reading, "m", "hud-unit");
            var controls = Box(top, "hud-controls", "hud-controls");
            var pauseButton = Action(
                controls,
                "",
                "hud-control pause-button icon-button",
                () => game.TogglePause()
            );
            pauseButton.name = "pause-button";
            pauseButton.tooltip = "Pause";
            pauseButton.Add(new RoadIcon("pause"));

            tutorial = Box(root, "first-run-tutorial", "screen");
            // The first-run lesson is only the tilting phone, no text.
            lessonPhone = new TiltPhoneIcon();
            tutorial.Add(lessonPhone);

            pause = Box(root, "pause", "modal-screen");
            var pc = Box(pause, "pause-card", "modal-card");
            Title(pc, "PAUSED");
            Action(pc, "RESUME", "primary big-button", () => game.TogglePause(), true).name =
                "resume";
            Action(pc, "RESTART", "secondary big-button", () => game.StartRun());
            Action(pc, "SETTINGS", "secondary big-button", OpenSettings);
            Action(pc, "HOME", "secondary big-button", () => game.ReturnToMenu());
            results = Box(root, "results", "modal-screen results-screen");
            var rc = Box(results, "result-card", "modal-card result-card");
            Title(rc, "CRASHED!");

            var summary = Box(rc, "result-summary", "result-summary");
            resultDistance = StatRow(summary, "DISTANCE", "result-distance");
            resultBest = StatRow(summary, "BEST DISTANCE", "result-best");
            recordLabel = Text(rc, "NEW RECORD", "record-label");
            Action(rc, "RESTART", "primary big-button", () => game.StartRun(), true).name = "retry";
            Action(rc, "HOME", "secondary big-button", () => game.ReturnToMenu()).name = "home";
            settingsCard = Box(root, "settings", "modal-screen");
            var sc = Box(settingsCard, "settings-card", "modal-card");
            Title(sc, "SETTINGS");
            sound = Action(
                sc,
                "",
                "toggle",
                () =>
                {
                    game.ToggleAudio();
                    RefreshSettings();
                }
            );
            sound.name = "sound";
            music = Action(
                sc,
                "",
                "toggle",
                () =>
                {
                    game.ToggleMusic();
                    RefreshSettings();
                }
            );
            music.name = "music";
            haptics = Action(
                sc,
                "",
                "toggle",
                () =>
                {
                    game.ToggleHaptics();
                    RefreshSettings();
                }
            );
            haptics.name = "haptics";
            Action(sc, "BACK", "primary big-button", CloseSettings, true).name = "settings-back";

            leaderboardCard = Box(root, "leaderboard", "modal-screen");
            var lc = Box(leaderboardCard, "leaderboard-card", "modal-card");
            Title(lc, "LEADERBOARD");
            boardList = Box(lc, "leaderboard-list", "leaderboard-list");
            boardMessage = Text(lc, "", "leaderboard-message body-copy");
            var bestBox = Box(lc, "leaderboard-best", "result-summary leaderboard-best");
            boardBest = StatRow(bestBox, "YOUR BEST", "leaderboard-best-value");
            boardAction = Action(lc, "", "secondary big-button", OnBoardAction);
            boardAction.name = "leaderboard-action";
            Action(lc, "BACK", "primary big-button", CloseLeaderboard, true).name =
                "leaderboard-back";
            statusStrip = new VisualElement
            {
                name = "status-strip",
                pickingMode = PickingMode.Ignore,
            };
            statusStrip.style.position = Position.Absolute;
            statusStrip.style.left = 0;
            statusStrip.style.right = 0;
            statusStrip.style.top = 0;
            statusStrip.style.backgroundColor = Color.black;
            root.Add(statusStrip); // added last, so it is drawn on top of everything

            RefreshLayout();
            RefreshSettings();
            Show("Menu");
        }

        public void OpenSettingsPanel()
        {
            OpenSettings();
        }

        void OpenSettings()
        {
            SettingsOpen = true;
            RefreshSettings();
            settingsCard.style.display = DisplayStyle.Flex;
        }

        public void CloseSettings()
        {
            SettingsOpen = false;
            settingsCard.style.display = DisplayStyle.None;
        }

        /// <summary>Closes whichever panel is open (the phone's back button).</summary>
        public void ClosePanels()
        {
            CloseSettings();
            CloseLeaderboard();
        }

        // ---------------------------------------------------------------- leaderboard

        public void OpenLeaderboard()
        {
            LeaderboardOpen = true;
            leaderboardCard.style.display = DisplayStyle.Flex;
            LoadLeaderboard();
        }

        public void CloseLeaderboard()
        {
            LeaderboardOpen = false;
            boardRequest++; // a late answer from Google Play is ignored
            leaderboardCard.style.display = DisplayStyle.None;
        }

        void LoadLeaderboard()
        {
            int request = ++boardRequest;
            ShowLeaderboard(new LeaderboardResult(LeaderboardStatus.Loading));
            if (!OnlineLeaderboard.Online && OnlineLeaderboard.Available)
            {
                ShowLeaderboard(new LeaderboardResult(LeaderboardStatus.Offline));
                return;
            }
            OnlineLeaderboard.Load(result =>
            {
                if (request != boardRequest || !LeaderboardOpen)
                    return;
                // A reinstalled game gets its best distance back from the leaderboard.
                game.RestoreBestDistance(result.PlayerMeters);
                ShowLeaderboard(result);
            });
        }

        /// <summary>The button under the list: SIGN IN when signed out, TRY AGAIN after a problem.</summary>
        void OnBoardAction()
        {
            if (boardStatus == LeaderboardStatus.SignedOut)
            {
                int request = ++boardRequest;
                ShowLeaderboard(new LeaderboardResult(LeaderboardStatus.Loading));
                OnlineLeaderboard.SignIn(ok =>
                {
                    if (request != boardRequest || !LeaderboardOpen)
                        return;
                    if (ok)
                        LoadLeaderboard();
                    else
                    {
                        ShowLeaderboard(new LeaderboardResult(LeaderboardStatus.SignedOut));
                    }
                });
            }
            else
                LoadLeaderboard();
        }

        /// <summary>Fills the panel. Public so the test run can show sample rows.</summary>
        public void ShowLeaderboard(LeaderboardResult result)
        {
            boardStatus = result.Status;
            boardList.Clear();
            boardBest.text = FormatDistance(game.BestDistance);
            string message = "";
            string action = "";
            switch (result.Status)
            {
                // Short states only (no explanations); YOUR BEST is always shown.
                case LeaderboardStatus.Offline:
                    message = "OFFLINE";
                    action = "TRY AGAIN";
                    break;
                case LeaderboardStatus.SignedOut:
                    action = "SIGN IN";
                    break;
                case LeaderboardStatus.Loading:
                    message = "LOADING...";
                    break;
                case LeaderboardStatus.Failed:
                    action = "TRY AGAIN";
                    break;
                case LeaderboardStatus.Ready:
                    if (result.Entries.Count == 0)
                        message = "NO SCORES YET";
                    break;
            }
            int shown = 0;
            foreach (var entry in result.Entries)
            {
                // The player's own line, when below the top ten, comes after a small gap.
                if (shown == OnlineLeaderboard.TopCount)
                    Box(boardList, "board-gap", "board-gap");
                BoardRow(entry);
                shown++;
            }
            boardList.style.display = shown > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            boardMessage.text = message;
            boardMessage.style.display = message.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            boardAction.text = action;
            boardAction.style.display = action.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void BoardRow(LeaderboardEntry entry)
        {
            var row = Box(
                boardList,
                "board-row",
                entry.IsPlayer ? "board-row board-player" : "board-row"
            );
            Text(row, entry.Rank > 0 ? entry.Rank.ToString() : "-", "board-rank");
            Text(row, entry.IsPlayer ? "YOU" : ReadableName(entry.Name), "board-name");
            Text(row, FormatDistance(entry.Meters), "board-meters");
        }

        /// <summary>Player names can use any alphabet; letters the game font cannot draw are
        /// left out (instead of showing as empty boxes).</summary>
        string ReadableName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "PLAYER";
            var text = new System.Text.StringBuilder();
            foreach (char c in name.Trim())
                if (c == ' ' || HasLetter(c))
                    text.Append(c);
            string readable = text.ToString().Trim();
            return readable.Length > 0 ? readable : "PLAYER";
        }

        void RefreshSettings()
        {
            sound.text = "SOUND";
            sound.SetToggle(game.AudioEnabled);
            music.text = "MUSIC";
            music.SetToggle(game.MusicEnabled);
            haptics.text = "VIBRATION";
            haptics.SetToggle(game.HapticsEnabled);
        }

        public void Show(string state)
        {
            ClosePanels();
            menu.style.display =
                state == "Menu" || state == "Launching" ? DisplayStyle.Flex : DisplayStyle.None;
            hud.style.display =
                state == "Launching" || state == "Driving" || state == "Paused"
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            pause.style.display = state == "Paused" ? DisplayStyle.Flex : DisplayStyle.None;
            results.style.display = state == "Results" ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshEntrance();
            RefreshTutorial();
        }

        public void ShowResults(bool record)
        {
            resultDistance.text = FormatDistance(game.Simulation.Distance);
            resultBest.text = FormatDistance(game.BestDistance);
            recordLabel.style.display = record ? DisplayStyle.Flex : DisplayStyle.None;
            Show("Results");
        }

        public void Refresh()
        {
            if (
                previousWidth != Screen.width
                || previousHeight != Screen.height
                || previousSafe != Screen.safeArea
            )
                RefreshLayout();
            // Android reports the notch size only once the window is fully set up: look again
            // every second for the first few seconds.
            if (Time.unscaledTime < 10 && Time.unscaledTime - lastInsetCheck > 1)
            {
                lastInsetCheck = Time.unscaledTime;
                float before = ScreenInsets.TopShare;
                ScreenInsets.Refresh();
                if (Mathf.Abs(before - ScreenInsets.TopShare) > .0001f)
                    RefreshLayout();
            }
            RefreshEntrance();
            RefreshTutorial();
            float meters = game.ScreenState == "Launching" ? 0 : game.Simulation.Distance;
            // Rebuild the label only when the shown value changes; per-frame string
            // formatting fed the garbage collector during every run.
            int shown =
                meters < 1000 ? Mathf.FloorToInt(meters) : 100000 + Mathf.FloorToInt(meters / 10);
            if (shown == shownDistance)
                return;
            shownDistance = shown;
            distance.text =
                meters < 1000
                    ? Mathf.FloorToInt(meters).ToString("N0")
                    : (Mathf.Floor(meters / 10) / 100).ToString("0.00");
            distanceUnit.text = meters < 1000 ? "m" : "km";
            // Kilometre readings carry a wider unit, so step the size down earlier.
            int width = distance.text.Length + (meters < 1000 ? 0 : 1);
            distance.EnableInClassList("compact-distance", width == 5);
            distance.EnableInClassList("long-distance", width > 5);
        }

        int shownDistance = -1;

        void RefreshTutorial()
        {
            bool visible = game.ScreenState == "Driving" && game.LessonWaiting;
            tutorial.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible || root.panel == null)
            {
                lessonShown = false;
                return;
            }
            if (!lessonShown)
            {
                lessonShown = true;
                lessonStarted = Time.unscaledTime;
            }
            // Only the tilting phone, centred over the open road ahead.
            lessonPhone.style.display = DisplayStyle.Flex;
            float size = lessonPhone.resolvedStyle.width;
            lessonPhone.style.left = (tutorial.resolvedStyle.width - size) * .5f;
            lessonPhone.style.top = tutorial.resolvedStyle.height * .2f;
            lessonPhone.Animate(Time.unscaledTime - lessonStarted, game.LessonDirection);
        }

        void RefreshEntrance()
        {
            bool entering = game.ScreenState == "Launching" || game.ScreenState == "Driving";
            float alpha = entering ? game.Entrance.Hud : 1;
            hud.style.opacity = alpha;
            hud.style.translate = new Translate(0, -12 * (1 - alpha), 0);
            hud.SetEnabled(game.ScreenState != "Launching" && alpha > .75f);
            menu.style.opacity = game.ScreenState == "Launching" ? game.Entrance.Menu : 1;
            menu.SetEnabled(game.ScreenState == "Menu");
            // Panels cover the screen fully: the buttons behind them are hidden, so they never
            // show through the dark background.
            menuButtons.style.display = PanelOpen ? DisplayStyle.None : DisplayStyle.Flex;
            if (game.ScreenState == "Paused")
                pause.style.display = SettingsOpen ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void RefreshLayout()
        {
            previousWidth = Screen.width;
            previousHeight = Screen.height;
            previousSafe = Screen.safeArea;
            bool portrait = Screen.height > Screen.width;
            settings.referenceResolution = portrait
                ? new Vector2Int(720, 1280)
                : new Vector2Int(1600, 900);
            root.EnableInClassList("portrait", portrait);
            float titleWidth = portrait ? 400 : 320;
            titleLogo.style.width = titleWidth;
            titleLogo.style.height = titleWidth / titleAspect;
            float scale = settings.referenceResolution.y / (float)Mathf.Max(1, Screen.height);
            var safe = Screen.safeArea;
            ScreenInsets.Refresh();
            float strip = ScreenInsets.TopShare * settings.referenceResolution.y;
            statusStrip.style.height = Length.Percent(ScreenInsets.TopShare * 100);
            foreach (
                var panel in new[]
                {
                    menu,
                    hud,
                    pause,
                    results,
                    settingsCard,
                    leaderboardCard,
                    tutorial,
                }
            )
            {
                panel.style.left = safe.xMin * scale;
                panel.style.right = (Screen.width - safe.xMax) * scale;
                panel.style.top = Mathf.Max((Screen.height - safe.yMax) * scale, strip);
                panel.style.bottom = safe.yMin * scale;
            }
        }

        static VisualElement Box(VisualElement parent, string name, string classes)
        {
            var v = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Classes(v, classes);
            // Panels, wells and the player's leaderboard line are painted in the UiPaint style.
            if (v.ClassListContains("modal-card"))
                Paint(v, UiPaint.Panel);
            else if (
                v.ClassListContains("result-summary") || v.ClassListContains("leaderboard-list")
            )
                Paint(v, UiPaint.Well);
            else if (v.ClassListContains("board-player"))
                Paint(v, (context, r) => UiPaint.GoldPlate(context, r, true));
            else if (v.ClassListContains("title-accent"))
                Paint(v, UiPaint.TitleAccent);
            parent.Add(v);
            return v;
        }

        static void Paint(VisualElement v, System.Action<MeshGenerationContext, Rect> draw)
        {
            v.generateVisualContent += context =>
            {
                var r = new Rect(0, 0, v.layout.width, v.layout.height);
                if (r.width > 2 && r.height > 2)
                    draw(context, r);
            };
            v.RegisterCallback<GeometryChangedEvent>(_ => v.MarkDirtyRepaint());
        }

        /// <summary>A panel's title with the gold stripe under it.</summary>
        void Title(VisualElement card, string value)
        {
            Text(card, value, "modal-title");
            Box(card, "title-accent", "title-accent");
        }

        static string FormatDistance(float meters)
        {
            return meters < 1000
                ? Mathf.FloorToInt(meters).ToString("N0") + " m"
                : (meters / 1000).ToString("0.00") + " km";
        }

        Label StatRow(VisualElement parent, string label, string name)
        {
            var row = Box(parent, name + "-row", "summary-row");
            Text(row, label, "summary-label");
            var value = Text(row, "", "summary-value");
            value.name = name;
            return value;
        }

        Label Text(VisualElement parent, string value, string classes)
        {
            var l = new Label(value) { pickingMode = PickingMode.Ignore };
            UseGameFont(l);
            Classes(l, classes);
            parent.Add(l);
            return l;
        }

        RaceButton Action(
            VisualElement parent,
            string value,
            string classes,
            Action callback,
            bool gold = false
        )
        {
            // Every button clicks (the click plays first, so turning the sound off still clicks).
            var b = new RaceButton(
                () =>
                {
                    game.UiTap();
                    callback();
                },
                gold
            )
            {
                text = value,
                focusable = true,
            };
            UseGameFont(b);
            Classes(b, classes);
            parent.Add(b);
            return b;
        }

        /// <summary>Sets the game font on an element (and so on everything inside it). Both
        /// font settings are set, because Unity's default theme font would otherwise win.
        /// The ready-made font asset (Resources/LilitaOne SDF, made by the build tools) comes
        /// first: UI Toolkit cannot turn the .ttf into one by itself on Android, where every text
        /// would then fall back to Unity's plain default font.</summary>
        void UseGameFont(VisualElement element)
        {
            if (gameFontAsset == null)
                gameFontAsset = Resources.Load<UnityEngine.TextCore.Text.FontAsset>(
                    "LilitaOne SDF"
                );
            if (gameFontAsset != null)
            {
                // Unity's "advanced" text system ignores ready-made font assets (and on Android it
                // cannot read the .ttf either), so the standard one draws the game's text.
                element.style.unityTextGenerator = TextGeneratorType.Standard;
                element.style.unityFontDefinition = FontDefinition.FromSDFFont(gameFontAsset);
                return;
            }
            if (gameFont == null)
                return;
            element.style.unityFont = gameFont;
            element.style.unityFontDefinition = FontDefinition.FromFont(gameFont);
        }

        UnityEngine.TextCore.Text.FontAsset gameFontAsset;

        /// <summary>Whether the game font can draw this letter (names keep only those).</summary>
        bool HasLetter(char c)
        {
            if (gameFontAsset == null)
                gameFontAsset = Resources.Load<UnityEngine.TextCore.Text.FontAsset>(
                    "LilitaOne SDF"
                );
            if (gameFontAsset != null)
                return gameFontAsset.HasCharacter(c);
            return gameFont == null || gameFont.HasCharacter(c);
        }

        static void Classes(VisualElement v, string classes)
        {
            foreach (var c in classes.Split(' '))
                v.AddToClassList(c);
        }

        void OnDestroy()
        {
            if (settings != null)
                Destroy(settings);
        }
    }
}
