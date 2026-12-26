#if UNITY_EDITOR || DEVELOPMENT_BUILD || ROAD_SWAY_CAPTURE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Unity.Profiling;

namespace RoadSway.Tests
{
    /// <summary>Plays the real game with an autopilot and records screenshots, frame times and run
    /// statistics. Desktop: <c>-capture &lt;dir&gt; [-captureSeconds N] [-captureReaction S]</c>.
    /// Android: push <c>capture.txt</c> (optional "seconds=N reaction=S") into the app's files folder.</summary>
    public sealed class AutoplayCapture : MonoBehaviour
    {
        int errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-capture");
            string directory = null;
            string options = "";
            if (i >= 0 && i + 1 < args.Length)
            {
                directory = args[i + 1];
                options = string.Join(" ", args);
            }
            else
            {
                string trigger = Path.Combine(Application.persistentDataPath, "capture.txt");
                if (!File.Exists(trigger))
                    return;
                directory = Path.Combine(Application.persistentDataPath, "Capture");
                options = File.ReadAllText(trigger);
            }
            // Keep running when the window is not in front (the game pauses otherwise).
            Application.runInBackground = true;
            var capture = new GameObject("Autoplay capture").AddComponent<AutoplayCapture>();
            capture.StartCoroutine(capture.Run(directory, options));
        }

        static float Option(string options, string name, float fallback)
        {
            foreach (
                var token in options.Split(
                    new[] { ' ', '\n', '\r', '\t' },
                    StringSplitOptions.RemoveEmptyEntries
                )
            )
                if (
                    token.StartsWith(name + "=")
                    && float.TryParse(
                        token.Substring(name.Length + 1),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float v
                    )
                )
                    return v;
            var parts = options.Split(' ');
            int index = Array.IndexOf(
                parts,
                "-capture" + char.ToUpperInvariant(name[0]) + name.Substring(1)
            );
            if (
                index >= 0
                && index + 1 < parts.Length
                && float.TryParse(
                    parts[index + 1],
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out float w
                )
            )
                return w;
            return fallback;
        }

        IEnumerator Shot(string directory, string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, name + ".png"));
            yield return null;
            yield return null;
            Debug.Log("CAPTURE_SHOT " + name);
        }

        /// <summary>Freezes the game and renders the player's car from a few close camera angles
        /// into square 2048 px images (no UI), then lets the game go on.</summary>
        IEnumerator HeroShots(string directory, string name)
        {
            var player = GameObject.Find("Player / Apex GT");
            var main = Camera.main;
            if (player == null || main == null)
                yield break;
            float scale = Time.timeScale;
            Time.timeScale = 0;
            yield return null;
            var car = player.transform;
            // Aim at the car body itself (it moves inside its root while changing lanes).
            var bounds = new Bounds(car.position, Vector3.zero);
            foreach (var r in player.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.gameObject.activeInHierarchy)
                    bounds.Encapsulate(r.bounds);
            var centre = bounds.center - Vector3.up * bounds.extents.y;
            // (camera offset, point looked at), in the car's own space; the car faces +z. The
            // car's near (rear) end fills most of the picture, so the camera aims between the
            // middle of the car and its rear, on the camera's side, to keep the car centred.
            var poses = new[]
            {
                (new Vector3(-2.3f, 1.6f, -6f), new Vector3(.9f, .7f, -.9f), 46f),
                (new Vector3(2.3f, 1.6f, -6f), new Vector3(-.9f, .7f, -.9f), 46f),
                (new Vector3(-1.5f, 2.2f, -6.8f), new Vector3(.6f, .75f, 0), 44f),
                (new Vector3(-3.1f, 1.2f, -5f), new Vector3(1.2f, .7f, -1f), 50f),
                (new Vector3(-1f, 2.7f, -7.6f), new Vector3(.4f, .7f, .6f), 42f),
            };
            var texture = new RenderTexture(2048, 2048, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 8,
            };
            var shot = new GameObject("Hero camera").AddComponent<Camera>();
            shot.CopyFrom(main);
            shot.targetTexture = texture;
            shot.aspect = 1;
            var image = new Texture2D(2048, 2048, TextureFormat.RGB24, false);
            for (int i = 0; i < poses.Length; i++)
            {
                var (offset, target, fov) = poses[i];
                shot.transform.position = centre + car.rotation * offset;
                shot.transform.LookAt(centre + car.rotation * target, Vector3.up);
                shot.fieldOfView = fov;
                shot.Render();
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 2048, 2048), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(
                    Path.Combine(directory, name + "-" + i + ".png"),
                    image.EncodeToPNG()
                );
            }
            Destroy(shot.gameObject);
            Destroy(image);
            texture.Release();
            Debug.Log("CAPTURE_HERO " + name);
            Time.timeScale = scale;
        }

        /// <summary>Triangles drawn this frame by kind of object (renderers the cameras see, including
        /// the shadow pass; LOD levels that are not selected count as unseen).</summary>
        static void Breakdown(Transform root)
        {
            var tris = new Dictionary<string, long>();
            var count = new Dictionary<string, int>();
            var casters = new Dictionary<string, long>();
            var meshes = new Dictionary<string, long>();
            var meshCount = new Dictionary<string, int>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || !r.isVisible)
                    continue;
                long t = 0;
                if (r is MeshRenderer)
                {
                    var f = r.GetComponent<MeshFilter>();
                    var m = f != null ? f.sharedMesh : null;
                    if (m != null)
                        for (int i = 0; i < m.subMeshCount; i++)
                            t += m.GetIndexCount(i) / 3;
                }
                else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                    for (int i = 0; i < sk.sharedMesh.subMeshCount; i++)
                        t += sk.sharedMesh.GetIndexCount(i) / 3;
                var a = r.transform;
                string key = a.name;
                while (a.parent != null && a.parent != root && a.parent.parent != root)
                    a = a.parent;
                key = a.name.Split(' ')[0];
                if (r.isPartOfStaticBatch)
                    key += " (static batch)";
                string mesh =
                    r is MeshRenderer
                        ? (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "?")
                        : r.name;
                meshes[mesh] = (meshes.TryGetValue(mesh, out long mt) ? mt : 0) + t;
                meshCount[mesh] = (meshCount.TryGetValue(mesh, out int mc) ? mc : 0) + 1;
                tris[key] = (tris.TryGetValue(key, out long x) ? x : 0) + t;
                count[key] = (count.TryGetValue(key, out int c) ? c : 0) + 1;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                    casters[key] = (casters.TryGetValue(key, out long y) ? y : 0) + t;
            }
            var top = new List<KeyValuePair<string, long>>(meshes);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < top.Count && i < 14; i++)
                Debug.Log(
                    $"CAPTURE_MESH {top[i].Key, -36} x{meshCount[top[i].Key], 3} tris {top[i].Value, 8}"
                );
            foreach (var kv in tris)
                if (kv.Value > 2000)
                    Debug.Log(
                        $"CAPTURE_BREAKDOWN {kv.Key, -30} renderers {count[kv.Key], 4} tris {kv.Value, 8} shadowCasterTris {(casters.TryGetValue(kv.Key, out long z) ? z : 0), 8}"
                    );
        }

        IEnumerator Run(string directory, string options)
        {
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception)
                    errors++;
            };
            Directory.CreateDirectory(directory);
            float seconds = Option(options, "seconds", 120);
            float reaction = Option(options, "reaction", .12f);
            // The loading screen, part way through loading.
            for (int frame = 0; frame < 12; frame++)
                yield return null;
            yield return Shot(directory, "00-loading");
            var game = FindAnyObjectByType<RoadSwayGame>();
            while (game == null || !game.IsReady)
            {
                yield return null;
                if (game == null)
                    game = FindAnyObjectByType<RoadSwayGame>();
            }
            game.PauseOnFocusLoss = false;
            game.KeysEnabled = false;
            game.ClockStart = Option(options, "clock", 0);
            Application.runInBackground = true;
            yield return new WaitForSeconds(1.2f);
            PlayerPrefs.DeleteKey(RoadSwayGame.LessonKey);
            game.ReturnToMenu();
            yield return new WaitForSeconds(.5f);
            yield return Shot(directory, "01-menu");
            var ui = FindAnyObjectByType<GameUI>();
            if (ui != null)
            {
                ui.OpenSettingsPanel();
                yield return new WaitForSeconds(.3f);
                yield return Shot(directory, "01b-settings");
                ui.CloseSettings();
                yield return new WaitForSeconds(.2f);
                ui.OpenLeaderboard();
                yield return new WaitForSeconds(.3f);
                yield return Shot(directory, "01c-leaderboard");
                // Sample rows: how the list looks on a phone that is signed in.
                var sample = new LeaderboardResult(LeaderboardStatus.Ready);
                string[] sampleNames =
                {
                    "SpeedyAli",
                    "Mira",
                    "NightRider",
                    "Zed",
                    "Kaya_99",
                    "Tomasz",
                    "Lena",
                    "R0adKing",
                    "Sam",
                    "Priya",
                };
                for (int i = 0; i < sampleNames.Length; i++)
                    sample.Entries.Add(
                        new LeaderboardEntry
                        {
                            Rank = i + 1,
                            Name = sampleNames[i],
                            Meters = 9800 - i * 730,
                        }
                    );
                sample.Entries.Add(
                    new LeaderboardEntry
                    {
                        Rank = 57,
                        Name = "",
                        Meters = 1290,
                        IsPlayer = true,
                    }
                );
                ui.ShowLeaderboard(sample);
                yield return new WaitForSeconds(.3f);
                yield return Shot(directory, "01d-leaderboard-list");
                ui.CloseLeaderboard();
                yield return new WaitForSeconds(.2f);
            }
            game.BeginRun();
            while (game.ScreenState != "Driving")
                yield return null;
            // First-run lesson: the road stops before a car in the player's lane; a held tilt
            // (through the real tilt input path) must change lanes and resume the road.
            float waited = 0;
            while (!game.LessonWaiting && waited < 12)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            bool lessonShown = game.LessonWaiting;
            bool lessonPassed = false;
            int lessonLane = game.Simulation.PlayerLane;
            if (lessonShown)
            {
                yield return new WaitForSeconds(.8f);
                yield return Shot(directory, "02-lesson");
                game.TiltOverride = game.LessonDirection * .45f;
                for (int i = 0; i < 30 && game.LessonWaiting; i++)
                    yield return null;
                lessonPassed =
                    !game.LessonWaiting
                    && game.Simulation.PlayerLane == lessonLane + game.LessonDirection;
                // Point-to-lane: the held tilt keeps the side lane; the autopilot takes over from here.
                yield return new WaitForSeconds(.45f);
                yield return Shot(directory, "03-after-tilt");
            }
            Debug.Log(
                $"CAPTURE_LESSON shown={lessonShown} passed={lessonPassed} lane={game.Simulation.PlayerLane}"
            );
            if (lessonShown && !lessonPassed)
                errors++;
            game.TiltOverride = null;
            int hapticsBefore = Haptics.Requests;
            game.Autopilot = new Autopilot { Reaction = reaction };
            var frames = new List<float>(8192);
            // Rendering and allocation counters while driving (averaged over the run).
            string[] names =
            {
                "Batches Count",
                "SetPass Calls Count",
                "Draw Calls Count",
                "Triangles Count",
                "Shadow Casters Count",
                "GC Allocated In Frame",
            };
            var recorders = new ProfilerRecorder[names.Length];
            for (int n = 0; n < names.Length; n++)
                recorders[n] = ProfilerRecorder.StartNew(
                    n == 5 ? ProfilerCategory.Memory : ProfilerCategory.Render,
                    names[n]
                );
            var sums = new double[names.Length];
            var peaks = new long[names.Length];
            int samples = 0;
            var simMs = new List<double>(8192);
            int gcBefore = GC.CollectionCount(0);
            long heapBefore = GC.GetTotalMemory(false);
            float[] shots = { 8, 25, 45, 70, 100, 150, 220, 300 };
            // -captureHero 1: also stop the action a few times and photograph the player's car
            // from close-up angles (for the app icon and store art), without the UI.
            float hero = Option(options, "hero", 0);
            float[] heroTimes = { 9, 15, 21, 27 };
            int nextHero = 0;
            int next = 0;
            bool broken = false;
            bool paused = false;
            while (game.ScreenState == "Driving" && game.Simulation.Elapsed < seconds)
            {
                frames.Add(Time.unscaledDeltaTime * 1000);
                if (game.Simulation.Elapsed > 3)
                {
                    samples++;
                    simMs.Add(game.LastSimMs);
                    for (int n = 0; n < names.Length; n++)
                    {
                        long v = recorders[n].Valid ? recorders[n].LastValue : -1;
                        sums[n] += v;
                        peaks[n] = Math.Max(peaks[n], v);
                    }
                }
                if (next < shots.Length && game.Simulation.Elapsed >= shots[next])
                {
                    yield return Shot(directory, "run-" + shots[next] + "s");
                    next++;
                }
                if (
                    hero > 0
                    && nextHero < heroTimes.Length
                    && game.Simulation.Elapsed >= heroTimes[nextHero]
                )
                {
                    yield return HeroShots(directory, "hero-" + heroTimes[nextHero]);
                    nextHero++;
                }
                if (!broken && game.Simulation.Elapsed >= 20)
                {
                    broken = true;
                    Breakdown(game.transform);
                }
                if (!paused && game.Simulation.Elapsed >= 14)
                {
                    paused = true;
                    game.TogglePause();
                    yield return new WaitForSecondsRealtime(.3f);
                    yield return Shot(directory, "pause");
                    game.TogglePause();
                }
                yield return null;
            }
            var sim = game.Simulation;
            bool crashed = sim.Crashed;
            if (crashed)
            {
                // The crash as it plays out (real seconds after the hit).
                float hit = Time.unscaledTime;
                float[] crashShots = { 0, .12f, .3f, .6f, 1.1f, 1.6f };
                for (int k = 0; k < crashShots.Length; k++)
                {
                    while (Time.unscaledTime - hit < crashShots[k])
                        yield return null;
                    yield return Shot(directory, k == 0 ? "crash" : "crash-" + (k + 1));
                }
                while (game.ScreenState != "Results")
                    yield return null;
                yield return new WaitForSeconds(.4f);
                yield return Shot(directory, "results");
            }
            game.Autopilot = null;
            frames.Sort();
            float p50 = frames.Count > 0 ? frames[frames.Count / 2] : 0;
            float p95 = frames.Count > 0 ? frames[(int)(frames.Count * .95f)] : 0;
            float max = frames.Count > 0 ? frames[frames.Count - 1] : 0;
            int late = 0;
            foreach (var f in frames)
                if (f > 20)
                    late++;
            Debug.Log("CAPTURE_HAPTICS " + Haptics.Status);
            Debug.Log("CAPTURE_END state " + game.ScreenState);
            simMs.Sort();
            if (simMs.Count > 0)
                Debug.Log(
                    $"CAPTURE_STATS simulation ms: p50 {simMs[simMs.Count / 2]:F3}, p99 {simMs[(int)(simMs.Count * .99f)]:F3}, max {simMs[simMs.Count - 1]:F3}; GC collections {GC.CollectionCount(0) - gcBefore}, managed heap {(GC.GetTotalMemory(false) - heapBefore) / 1024} KB growth"
                );
            for (int n = 0; n < names.Length; n++)
            {
                Debug.Log(
                    $"CAPTURE_STATS {names[n]}: mean {sums[n] / Math.Max(1, samples):F0}, peak {peaks[n]} (valid {recorders[n].Valid})"
                );
                recorders[n].Dispose();
            }
            Debug.Log(
                $"CAPTURE_STATS screen {Screen.width}x{Screen.height} msaa {QualitySettings.antiAliasing} shadows {QualitySettings.shadows} cascades {QualitySettings.shadowCascades} shadowDistance {QualitySettings.shadowDistance} lodBias {QualitySettings.lodBias} lightweight {HighwayWorld.LightweightRendering}"
            );
            Debug.Log(
                $"CAPTURE_COMPLETE errors={errors} seconds={sim.Elapsed:F1} crashed={crashed} score={sim.Score} distance={sim.Distance:F0} topSpeed={sim.TopSpeed:F0} nearMisses={sim.NearMisses} bestCombo={sim.BestCombo} overtakes={sim.Overtakes} playerMoves={sim.PlayerMoves} laneChanges={sim.LaneChanges} guardFixes={sim.GuardFixes} haptics={Haptics.Requests - hapticsBefore} frames={frames.Count} p50ms={p50:F1} p95ms={p95:F1} maxms={max:F1} lateFrames={late}"
            );
            if (Application.isMobilePlatform)
            {
                try
                {
                    File.Delete(Path.Combine(Application.persistentDataPath, "capture.txt"));
                }
                catch { }
            }
            Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}
#endif
