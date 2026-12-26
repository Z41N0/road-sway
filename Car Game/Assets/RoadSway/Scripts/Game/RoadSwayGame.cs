using System;
using System.Collections;
using UnityEngine;

namespace RoadSway
{
    /// <summary>Endless highway: tilt the phone to change lanes through traffic that drives (and
    /// changes lanes) on its own, while your speed keeps climbing.</summary>
    [DisallowMultipleComponent]
    public sealed partial class RoadSwayGame : MonoBehaviour
    {
        [Header("Reused project assets")]
        // The one font used for every text in the game (Fonts/LilitaOne.ttf).
        [SerializeField]
        Font gameFont;

        [SerializeField]
        Shader sunsetShader = null;

        [Header("Traffic")]
        [SerializeField, Range(32, 64)]
        int poolSize = 48;

        [Header("Tilt steering")]
        [SerializeField, Range(.25f, .6f)]
        float playerLaneChangeDuration = .32f;

        [Tooltip(
            "Degrees of tilt from level (phone edge horizontal) that move the car to a side lane."
        )]
        [SerializeField, Range(5, 20)]
        float tiltEngageAngle = 12;

        [Tooltip("Back within this many degrees of level, the car returns to the middle lane.")]
        [SerializeField, Range(2, 12)]
        float tiltCentreAngle = 6;

        [Header("Racing chase camera")]
        [SerializeField]
        float cameraHeight = 5.2f;

        [SerializeField]
        float cameraDistance = 9.4f;

        [SerializeField]
        float lookAhead = 22;

        [SerializeField]
        float lookHeight = .5f;

        [SerializeField, Range(40, 75)]
        float fieldOfView = 53;

        [SerializeField, Range(.05f, .5f)]
        float cameraSmoothing = .18f;

        [SerializeField, Range(0, .6f)]
        float impactShake = .24f;

        [Tooltip(
            "Share of the car's sideways position the camera follows: lower keeps the road centred."
        )]
        [SerializeField, Range(0, 1)]
        float cameraFollow = .72f;

        public TrafficSimulation Simulation { get; } = new TrafficSimulation();
        public string ScreenState { get; private set; } = "Menu";
        public bool IsReady { get; private set; }
        public float SpeedKmh { get; private set; }
        public RunVariation Variation { get; private set; }

        /// <summary>Seconds into the 25-minute day when a run starts (0 = morning). Only the test
        /// captures change it, to look at dusk (about 420) and night (about 750).</summary>
        public float ClockStart;
        public bool AudioEnabled { get; private set; }
        public bool MusicEnabled { get; private set; }
        public bool HapticsEnabled { get; private set; }

        public float BestDistance
        {
            get { return PlayerPrefs.GetFloat(Key + "BestDistance", 0); }
        }

        /// <summary>After reinstalling, the leaderboard still knows the player's best distance:
        /// take it back if it is higher than the one saved on this phone.</summary>
        public void RestoreBestDistance(long leaderboardMeters)
        {
            if (leaderboardMeters <= BestDistance)
                return;
            PlayerPrefs.SetFloat(Key + "BestDistance", leaderboardMeters);
            PlayerPrefs.Save();
        }

        /// <summary>First run: the road stops before the first car in the player's lane until the
        /// player tilts (the lesson card shows meanwhile).</summary>
        public bool LessonWaiting { get; private set; }

        /// <summary>The lane change the lesson asks for (-1 left, 1 right).</summary>
        public int LessonDirection { get; private set; } = -1;

        /// <summary>Captures and tests drive the car with this instead of tilt input.</summary>
        public Autopilot Autopilot;

        /// <summary>Test captures hold a tilt with this instead of the sensor (sideways
        /// gravity, -1..1: 0.17 is about 10 degrees).</summary>
        public float? TiltOverride;
        public bool NewRecord { get; private set; }

        // Every saved setting and record starts with this name (PlayerPrefs keys). Changing it
        // after the game is published would wipe every player's best distance and settings.
        public const string Key = "RoadSway.";
        public const string LessonKey = Key + "TiltLessonDone";
        readonly TiltSteering tilt = new TiltSteering();

        // Gyro-fused gravity is clean (no hand shake), but its axes are only trusted once they
        // have been seen to agree with the accelerometer's, including the sideways sign.
        int gyroTrust;
        float gyroAgreement;
        bool lessonPending;
        readonly SteeringRebound steeringRebound = new SteeringRebound();

        readonly System.Random runRandom = new System.Random(Guid.NewGuid().GetHashCode());
        HighwayWorld world;
        GameUI ui;
        GameAudio sound;
        TrafficCarView[] visuals;
        Transform player;
        Transform playerBody;
        Quaternion playerBodyRotation;
        Vector3 playerBodyRest;
        Camera view;
        Vector3 cameraVelocity;
        float cameraBank;
        AdaptiveQuality quality;
        float shake;
        float launchTime;
        float roadOffset;
        float crashSpeed;

        // Crash sequence state (see BeginCrash / StepCrash).
        float crashTime;
        float crashX;
        float crashSlide;
        float crashYaw;
        float crashYawVelocity;
        float crashSpinTarget;
        float crashRoad;
        float crashHitYaw;
        int crashSide;
        bool crashFront;
        CrashEffects crashEffects;
        const float CrashLength = 2.1f;
        public RunEntranceState Entrance
        {
            get { return RunEntrance.Sample(launchTime); }
        }

        IEnumerator Start()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortraitUpsideDown = false;
            if (!Application.isMobilePlatform && Screen.width >= Screen.height)
                Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            ApplyRenderProfile(HighwayWorld.LightweightRendering);
            if (Application.isMobilePlatform)
            {
                quality = new AdaptiveQuality();
                quality.Begin(Screen.width, Screen.height);
            }
            CorePinning.Apply(true);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Input.simulateMouseWithTouches = false;
            AudioEnabled = PlayerPrefs.GetInt(Key + "Audio", 1) == 1;
            MusicEnabled = PlayerPrefs.GetInt(Key + "Music", 1) == 1;
            HapticsEnabled = PlayerPrefs.GetInt(Key + "Vibration", 1) == 1;
            Haptics.Enabled = HapticsEnabled;
            if (SystemInfo.supportsGyroscope)
                Input.gyro.enabled = true;
            Haptics.Prepare();
            if (gameFont == null)
                gameFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cameraObject = new GameObject("ROAD SWAY / chase camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.AddComponent<Camera>();
            view.nearClipPlane = .15f;
            view.farClipPlane = 550;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(20 / 255f, 29 / 255f, 40 / 255f);
            view.cullingMask = 0;
            view.allowHDR = !HighwayWorld.LightweightRendering;
            view.allowMSAA = true;
            cameraObject.AddComponent<AudioListener>();
            var loading = LoadingScreen.Create();
            yield return null;
            var worldObject = new GameObject("Recycled daylight highway");
            worldObject.transform.SetParent(transform, false);
            world = worldObject.AddComponent<HighwayWorld>();
            var building = world.BuildSteps(
                sunsetShader,
                progress => loading.Progress = progress * .75f
            );
            while (building.MoveNext())
                yield return building.Current;
            player = world.BuildPlayer();
            playerBody = player.GetChild(0);
            playerBodyRotation = playerBody.localRotation;
            playerBodyRest = playerBody.localPosition;
            visuals = new TrafficCarView[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var car = world.BuildTraffic(i, out Vector2 size, out int look, out bool heavy);
                visuals[i] = car.AddComponent<TrafficCarView>();
                visuals[i].Build(size, heavy, look, world.TailLamp, world.BrakeLamp);
                if (i % 6 == 5)
                {
                    loading.Progress = .75f + .17f * (i + 1) / poolSize;
                    yield return null;
                }
            }
            view.cullingMask = ~0;
            sound = gameObject.AddComponent<GameAudio>();
            sound.Build(AudioEnabled);
            sound.MusicEnabled = MusicEnabled;
            Simulation.NearMiss = OnNearMiss;
            Simulation.Crash = OnCrash;
            Simulation.PlayerMoveRefused = BlockedSteering;
            Simulation.PlayerMoveStarted = d =>
            {
                steeringRebound.Reset();
                ApplySteeringFeedback(0);
                sound.Confirm();
                Haptics.Tap();
            };
            crashEffects = CrashEffects.Create(transform);
            ui = gameObject.AddComponent<GameUI>();
            ui.Build(this, gameFont);
            OnlineLeaderboard.Start(BestDistance);
            IsReady = true;
            PrepareRoad();
            ScreenState = "Menu";
            ui.Show("Menu");
            PositionCamera(1, true);
            loading.Progress = 1;
            yield return loading.Finish();
        }

        /// <summary>Render settings (see the phone performance notes in the README).</summary>
        static void ApplyRenderProfile(bool mobile)
        {
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.antiAliasing = 4;
            if (mobile)
            {
                QualitySettings.realtimeReflectionProbes = false;
                QualitySettings.pixelLightCount = 1;
                QualitySettings.shadowResolution = ShadowResolution.High;
                QualitySettings.shadowCascades = 1;
                QualitySettings.shadowDistance = 55;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                QualitySettings.lodBias = 1;
                QualitySettings.globalTextureMipmapLimit = 0;
                foreach (
                    var name in new[]
                    {
                        "RoadSway/HighwayLit",
                        "RoadSway/Foliage",
                        "RoadSway/Asphalt",
                        "Standard",
                    }
                )
                {
                    var shader = Shader.Find(name);
                    if (shader != null)
                        shader.maximumLOD = 150;
                }
                QualitySettings.antiAliasing = 2;
                // Hard shadows: one shadow-map tap per pixel instead of a filtered kernel.
                QualitySettings.shadows = ShadowQuality.HardOnly;
                // Render resolution, MSAA and the 60 Hz display request are set by AdaptiveQuality.
                return;
            }
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowCascade2Split = .28f;
            QualitySettings.shadowDistance = 110;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.lodBias = 1.2f;
        }

        void Update()
        {
            if (!IsReady)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (ui.PanelOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    ui.ClosePanels();
                PositionCamera(dt, false);
                // Settings switches (sound, music) take effect while the panel is still open.
                StepAudio(dt);
                ui.Refresh();
                return;
            }
            if (KeysEnabled && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)))
            {
                if (ScreenState == "Driving" || ScreenState == "Paused")
                    TogglePause();
                else if (ScreenState == "Results")
                    ReturnToMenu();
            }
            if (
                KeysEnabled
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            )
            {
                if (ScreenState == "Menu")
                    BeginRun();
                else if (ScreenState == "Results")
                    StartRun();
                else if (ScreenState == "Paused")
                    TogglePause();
            }
            if (
                KeysEnabled
                && Input.GetKeyDown(KeyCode.R)
                && (ScreenState == "Driving" || ScreenState == "Paused" || ScreenState == "Results")
            )
                StartRun();
            switch (ScreenState)
            {
                case "Driving":
                    Drive(dt);
                    if (quality != null && !LessonWaiting)
                        quality.Sample(Time.unscaledDeltaTime);
                    break;
                case "Menu":
                    KeepReadingTilt(dt);
                    world.StepMenu(dt);
                    player.localPosition = new Vector3(
                        0,
                        Mathf.Sin(Time.unscaledTime * 10) * .009f,
                        0
                    );
                    player.localRotation = Quaternion.Euler(
                        0,
                        Mathf.Sin(Time.unscaledTime * .7f) * .35f,
                        0
                    );
                    break;
                case "Launching":
                    KeepReadingTilt(dt);
                    launchTime += dt;
                    world.StepMenu(
                        dt,
                        Mathf.Lerp(14, Difficulty.LaunchSpeed / 3.6f, Entrance.Camera)
                    );
                    if (launchTime >= RunEntrance.ControlTime)
                    {
                        ScreenState = "Driving";
                        roadOffset = world.MenuDistance;
                        ResetTilt();
                        ui.Show("Driving");
                    }
                    break;
                case "Crashing":
                    StepCrash(dt);
                    break;
            }
            if (ScreenState != "Paused")
                PositionCamera(dt, false);
            SyncTraffic();
            StepAudio(dt);
            ui.Refresh();
        }

        void StepAudio(float dt)
        {
            bool entering = ScreenState == "Launching" || ScreenState == "Driving";
            float audioSpeed =
                ScreenState == "Launching"
                    ? Mathf.Lerp(50, Difficulty.LaunchSpeed, Entrance.Camera)
                    : SpeedKmh;
            sound.Step(
                audioSpeed,
                entering && !LessonWaiting ? Entrance.DriveAudio : 0,
                entering ? Entrance.Feedback : 1,
                dt
            );
        }

        void Drive(float dt)
        {
            launchTime = Mathf.Min(RunEntrance.SettleTime, launchTime + dt);
            if (Autopilot != null)
            {
                lessonPending = LessonWaiting = false;
                Autopilot.Act(Simulation, dt);
            }
            else
                ReadSteering(dt);
            if (LessonWaiting)
            {
                ApplySteeringFeedback(dt);
                return;
            }
            if (lessonPending)
                CheckLesson();
            if (LessonWaiting)
                return;
            simWatch.Restart();
            Simulation.Step(dt);
            LastSimMs = simWatch.Elapsed.TotalMilliseconds;
            SpeedKmh = Simulation.PlayerSpeed;
            world.Step(roadOffset + Simulation.Distance);
            world.SetTimeOfDay(ClockStart + Variation.TimeOfDay + Simulation.Elapsed);
            PosePlayer(dt);
            if (!Simulation.Running)
                BeginCrash();
        }

        void PosePlayer(float dt)
        {
            player.localPosition = new Vector3(
                Simulation.PlayerX,
                Mathf.Sin(Simulation.Elapsed * 14) * .008f,
                0
            );
            float heading =
                Mathf.Atan2(Simulation.PlayerLateralVelocity, Mathf.Max(5, SpeedKmh / 3.6f))
                * Mathf.Rad2Deg;
            var steering = Quaternion.Euler(
                0,
                Mathf.Clamp(heading, -9, 9),
                -Mathf.Clamp(heading * .06f, -.6f, .6f)
            );
            player.localRotation = Quaternion.Slerp(
                player.localRotation,
                steering,
                1 - Mathf.Exp(-dt * 10)
            );
            ApplySteeringFeedback(dt);
        }

        // ---------------------------------------------------------------- run flow

        /// <summary>The click of a menu button.</summary>
        public void UiTap()
        {
            sound.Tap();
        }

        public void BeginRun()
        {
            if (!IsReady || ScreenState != "Menu" || ui.PanelOpen)
                return;
            launchTime = 0;
            ScreenState = "Launching";
            ui.Show("Launching");
        }

        /// <summary>Restart straight into driving (results, pause, R key).</summary>
        public void StartRun()
        {
            if (!IsReady)
                return;
            PrepareRoad();
            ScreenState = "Driving";
            launchTime = .6f;
            roadOffset = world.MenuDistance;
            sound.SilenceEffects();
            ui.Show("Driving");
            SyncTraffic();
            PositionCamera(1, true);
            ResetTilt();
        }

        /// <summary>A fresh road: new seed, roadside order, fleet order and opening traffic. The menu
        /// shows it (frozen), so pressing Play drives straight into the same cars.</summary>
        void PrepareRoad()
        {
            int seed = runRandom.Next(1, int.MaxValue);
            Variation = new RunVariation(seed);
            world.BeginRoute(Variation);
            roadOffset = world.MenuDistance;
            for (int i = visuals.Length - 1; i > 0; i--)
            {
                int j = runRandom.Next(i + 1);
                var v = visuals[i];
                visuals[i] = visuals[j];
                visuals[j] = v;
            }
            var slots = new CarFootprint[visuals.Length];
            for (int i = 0; i < visuals.Length; i++)
                slots[i] = new CarFootprint(
                    visuals[i].Dimensions.x,
                    visuals[i].Dimensions.y,
                    visuals[i].Heavy,
                    visuals[i].Look
                );
            foreach (var v in visuals)
            {
                v.Clear();
                v.gameObject.SetActive(false);
            }
            Simulation.Configure(slots);
            Simulation.Start(seed);
            Simulation.Populate(7);
            Autopilot?.Reset();
            Simulation.PlayerChangeDuration = playerLaneChangeDuration;
            SpeedKmh = Simulation.PlayerSpeed;
            shake = 0;
            NewRecord = false;
            lessonPending = PlayerPrefs.GetInt(LessonKey, 0) == 0;
            LessonWaiting = false;
            steeringRebound.Reset();
            crashEffects.Clear();
            crashX = crashTime = 0;
            player.localPosition = Vector3.zero;
            player.localRotation = Quaternion.identity;
            playerBody.localRotation = playerBodyRotation;
            playerBody.localPosition = playerBodyRest;
            world.Step(roadOffset);
            world.SetTimeOfDay(ClockStart + Variation.TimeOfDay);
        }

        public void TogglePause()
        {
            if (ScreenState == "Driving")
            {
                ScreenState = "Paused";
                sound.SilenceEffects();
                ui.Show("Paused");
            }
            else if (ScreenState == "Paused")
            {
                ScreenState = "Driving";
                ResetTilt();
                ui.Show("Driving");
            }
        }

        public void ReturnToMenu()
        {
            sound.SilenceEffects();
            SpeedKmh = 0;
            shake = 0;
            PrepareRoad();
            ScreenState = "Menu";
            ui.Show("Menu");
            PositionCamera(1, true);
        }

        void SyncTraffic()
        {
            // Cars past the fog end are pure fog colour: skip drawing them until they emerge.
            float visibleLimit = RenderSettings.fog
                ? RenderSettings.fogEndDistance + 12
                : view.farClipPlane;
            bool frozen =
                ScreenState == "Paused"
                || ScreenState == "Menu"
                || ScreenState == "Launching"
                || LessonWaiting;
            for (int i = 0; i < visuals.Length; i++)
            {
                var car = i < Simulation.Cars.Count ? Simulation.Cars[i] : null;
                bool active = car != null && car.Active && car.Z < visibleLimit;
                if (visuals[i].gameObject.activeSelf != active)
                    visuals[i].gameObject.SetActive(active);
                if (active)
                    visuals[i].Sync(car, frozen);
            }
        }

        public void ToggleAudio()
        {
            AudioEnabled = !AudioEnabled;
            sound.Enabled = AudioEnabled;
            if (!AudioEnabled)
                sound.SilenceEffects();
            SaveSettings();
        }

        public void ToggleMusic()
        {
            MusicEnabled = !MusicEnabled;
            sound.MusicEnabled = MusicEnabled;
            SaveSettings();
        }

        public void ToggleHaptics()
        {
            HapticsEnabled = !HapticsEnabled;
            Haptics.Enabled = HapticsEnabled;
            if (HapticsEnabled)
                Haptics.TestPulse();
            SaveSettings();
        }

        void SaveSettings()
        {
            PlayerPrefs.SetInt(Key + "Audio", AudioEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Key + "Music", MusicEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Key + "Vibration", HapticsEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Captures turn this off so keys typed elsewhere on the PC cannot pause or restart a run.</summary>
        public bool KeysEnabled = true;

        /// <summary>Milliseconds the traffic simulation took last frame (captures measure spikes).</summary>
        public double LastSimMs { get; private set; }
        readonly System.Diagnostics.Stopwatch simWatch = new System.Diagnostics.Stopwatch();

        /// <summary>Captures turn this off so a desktop run keeps going in an unfocused window.</summary>
        public bool PauseOnFocusLoss = true;

        void OnApplicationFocus(bool focus)
        {
            if (!focus && PauseOnFocusLoss && IsReady && ScreenState == "Driving")
                TogglePause();
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && PauseOnFocusLoss && IsReady && ScreenState == "Driving")
                TogglePause();
        }

        void OnDestroy()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }
    }
}
