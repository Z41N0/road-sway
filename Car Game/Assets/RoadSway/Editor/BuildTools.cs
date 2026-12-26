#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace RoadSway.Editor
{
    /// <summary>The "ROAD SWAY" menu in the Unity editor: open the game scene and build the Windows or
    /// Android version. The same methods can be run from the command line (Unity batch mode).</summary>
    public static class BuildTools
    {
        public const string ScenePath = "Assets/RoadSway/Scenes/RoadSway.unity";

        /// <summary>The app's ID on Google Play. It can never change after the first upload.</summary>
        public const string AppId = "com.roadsway.game";

        /// <summary>The version players see in the Play Store (for example "1.0.0").</summary>
        public const string Version = "1.0.1";

        /// <summary>Google Play needs a bigger number for every upload: add 1 before each new
        /// Play build (1, 2, 3, ...).</summary>
        public const int VersionCode = 5;

        /// <summary>The newest Android version the game is made for (Google Play requires a recent one).</summary>
        const int TargetAndroidApi = 36;

        [MenuItem("ROAD SWAY/Open Game")]
        public static void OpenGame()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("ROAD SWAY/Build Windows")]
        public static void BuildWindows()
        {
            BuildWindowsPlayer(false);
        }

        public static void BuildCaptureWindows()
        {
            BuildWindowsPlayer(false, true);
        }

        static void BuildWindowsPlayer(bool development, bool capture = false)
        {
            PlayerSettings.productName = "Road Sway";
            PlayerSettings.SetApplicationIdentifier(
                UnityEditor.Build.NamedBuildTarget.Standalone,
                AppId
            );
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            EnsureUIAssets();
            EnsureShaders();
            EnsureGameFont();
            ApplyBranding();
            var sky = Shader.Find("RoadSway/SunsetSky");
            foreach (var message in ShaderUtil.GetShaderMessages(sky))
                if (message.severity.ToString() == "Error")
                    throw new Exception("Sunset shader: " + message.message);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Direct3D11 }
            );
            string output = Path.GetFullPath(
                Path.Combine(Application.dataPath, "../../Builds/RoadSway/RoadSway.exe")
            );
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(
                new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    extraScriptingDefines = capture ? new[] { "ROAD_SWAY_CAPTURE" } : new string[0],
                    options = development ? BuildOptions.Development : BuildOptions.None,
                }
            );
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception(
                    "ROAD SWAY build failed: "
                        + report.summary.result
                        + ". See the Console for details."
                );
            Debug.Log("ROAD_SWAY_BUILD_PASSED: " + output);
        }

        /// <summary>Phone test build: an APK you can copy to a phone and install (debug-signed).
        /// Batchmode: -buildTarget Android -executeMethod RoadSway.Editor.BuildTools.BuildAndroid</summary>
        [MenuItem("ROAD SWAY/Build Android APK (phone test)")]
        public static void BuildAndroid()
        {
            BuildAndroidPlayer(AndroidBuild.TestApk);
        }

        /// <summary>Phone profiling build: adds the capture scripts (AutoplayCapture) and
        /// CPU/GPU frame-timing stats.</summary>
        public static void BuildAndroidCapture()
        {
            BuildAndroidPlayer(AndroidBuild.CaptureApk);
        }

        /// <summary>The file you upload to Google Play: an Android App Bundle (.aab) signed with
        /// your upload key (see GooglePlay/README.md for the one-time key setup).
        /// Batchmode: -buildTarget Android -executeMethod RoadSway.Editor.BuildTools.BuildGooglePlay</summary>
        [MenuItem("ROAD SWAY/Build Google Play bundle (AAB)")]
        public static void BuildGooglePlay()
        {
            BuildAndroidPlayer(AndroidBuild.GooglePlayBundle);
        }

        enum AndroidBuild
        {
            TestApk,
            CaptureApk,
            GooglePlayBundle,
        }

        static void BuildAndroidPlayer(AndroidBuild kind)
        {
            bool capture = kind == AndroidBuild.CaptureApk;
            bool googlePlay = kind == AndroidBuild.GooglePlayBundle;
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.productName = "Road Sway";
            PlayerSettings.SetApplicationIdentifier(android, AppId);
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetAndroidApi;
            // The notch and status-bar strip stay black: the game does not draw behind them.
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            EditorUserBuildSettings.buildAppBundle = googlePlay;
            PlayerSettings.enableFrameTimingStats = capture;
            // Fully optimised native code: the traffic route proofs are CPU-bound on phones.
            PlayerSettings.SetIl2CppCompilerConfiguration(
                android,
                Il2CppCompilerConfiguration.Master
            );
            PlayerSettings.SetIl2CppCodeGeneration(
                android,
                UnityEditor.Build.Il2CppCodeGeneration.OptimizeSpeed
            );
            EnsureUIAssets();
            EnsureShaders();
            EnsureGameFont();
            ApplyBranding();
            // The leaderboard: connect to Google Play Games when its IDs are available
            // (and add Google's Play Games library to the Gradle build only then).
            PlayGamesSetup.Apply(out string playGames);
            Debug.Log("ROAD_SWAY_PLAY_GAMES " + playGames);
            string file =
                googlePlay ? "../../Builds/RoadSway-GooglePlay/RoadSway-" + Version + ".aab"
                : capture ? "../../Builds/RoadSway-Android-Capture/RoadSway.apk"
                : "../../Builds/RoadSway-Android/RoadSway.apk";
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, file));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            if (googlePlay)
                UseUploadKey();
            else
                PlayerSettings.Android.useCustomKeystore = false;
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(
                    new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = output,
                        target = BuildTarget.Android,
                        extraScriptingDefines = capture
                            ? new[] { "ROAD_SWAY_CAPTURE" }
                            : new string[0],
                        options = BuildOptions.None,
                    }
                );
            }
            finally
            {
                // Never leave the key passwords in the editor after the build.
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
            }
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception(
                    "ROAD SWAY Android build failed: "
                        + report.summary.result
                        + ". See the Console for details."
                );
            Debug.Log("ROAD_SWAY_ANDROID_BUILD_PASSED: " + output);
        }

        /// <summary>Signs the Google Play bundle with your upload key. The key and its passwords
        /// live in Signing/upload-key.properties next to the project folders (never inside the
        /// Unity project, never shared). GooglePlay/README.md explains how to make it.</summary>
        static void UseUploadKey()
        {
            string settingsFile = FindSigningFile();
            if (settingsFile == null)
                throw new Exception(
                    "ROAD SWAY: no upload key found. Make Signing/upload-key.properties first "
                        + "(see GooglePlay/README.md)."
                );
            var values = File.ReadAllLines(settingsFile)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith("#") && line.Contains("="))
                .ToDictionary(
                    line => line.Substring(0, line.IndexOf('=')).Trim(),
                    line => line.Substring(line.IndexOf('=') + 1).Trim()
                );
            string Read(string name)
            {
                if (!values.TryGetValue(name, out string value) || value.Length == 0)
                    throw new Exception("ROAD SWAY: " + name + " is missing in " + settingsFile);
                return value;
            }
            string keystore = Read("keystore");
            if (!Path.IsPathRooted(keystore))
                keystore = Path.Combine(Path.GetDirectoryName(settingsFile), keystore);
            if (!File.Exists(keystore))
                throw new Exception("ROAD SWAY: the upload key file was not found: " + keystore);
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
            PlayerSettings.Android.keystorePass = Read("storePassword");
            PlayerSettings.Android.keyaliasName = Read("alias");
            PlayerSettings.Android.keyaliasPass = Read("keyPassword");
        }

        /// <summary>Looks for Signing/upload-key.properties in the folders above the Unity project,
        /// so it works from both "Car Game" and "BuildWorkspace/UnityProject".</summary>
        static string FindSigningFile()
        {
            var folder = new DirectoryInfo(
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
            );
            for (int i = 0; i < 4 && folder != null; i++, folder = folder.Parent)
            {
                string path = Path.Combine(folder.FullName, "Signing", "upload-key.properties");
                if (File.Exists(path))
                    return path;
            }
            return null;
        }

        /// <summary>No Unity splash or logo: the game opens straight into its own loading
        /// screen. Installs the Road Sway icon for desktop and Android (legacy, round, adaptive).</summary>
        public static void ApplyBranding()
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(
                20 / 255f,
                29 / 255f,
                40 / 255f
            );
            const string folder = "Assets/RoadSway/Branding/";
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "AppIcon.png");
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>(
                folder + "AdaptiveForeground.png"
            );
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>(
                folder + "AdaptiveBackground.png"
            );
            if (icon == null)
            {
                Debug.LogWarning("Road Sway icon missing: run Tools/make_roadsway_icon.py");
                return;
            }
            PlayerSettings.SetIcons(
                UnityEditor.Build.NamedBuildTarget.Unknown,
                new[] { icon },
                IconKind.Application
            );
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var entry in icons)
                {
                    if (entry.maxLayerCount >= 2 && foreground != null && background != null)
                        entry.SetTextures(background, foreground);
                    else
                        entry.SetTexture(icon);
                }
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
        }

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            EditorApplication.delayCall += EnsureShaders;
            EditorApplication.delayCall += EnsureUIAssets;
        }

        public static void EnsureUIAssets()
        {
            const string path = "Assets/RoadSway/Resources/GamePanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel != null)
                return;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.name = "Game Panel";
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/RoadSway/Resources/GameTheme.tss"
            );
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 900);
            panel.match = 1;
            AssetDatabase.CreateAsset(panel, path);
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        public const string GameFontPath = "Assets/RoadSway/Fonts/LilitaOne.ttf";
        public const string GameFontAssetPath = "Assets/RoadSway/Resources/LilitaOne SDF.asset";

        /// <summary>Makes the ready-to-draw copy of the game font (every letter Lilita One has,
        /// drawn once into a texture). UI Toolkit can turn a .ttf into this by itself while the game
        /// runs, but on Android that fails and every text falls back to Unity's plain default font,
        /// so the game uses this pre-made asset instead.</summary>
        [MenuItem("ROAD SWAY/Rebuild Game Font")]
        public static void RebuildGameFont()
        {
            AssetDatabase.DeleteAsset(GameFontAssetPath);
            EnsureGameFont();
        }

        public static void EnsureGameFont()
        {
            if (
                AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(
                    GameFontAssetPath
                ) != null
            )
                return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(GameFontPath);
            if (font == null)
                return;
            var asset = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(
                font,
                64,
                7,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                2048,
                2048,
                UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic,
                true
            );
            var letters = new System.Text.StringBuilder();
            // Lilita One covers Basic Latin, Latin-1 and the common punctuation (letters it
            // lacks are reported as missing and left out).
            for (int c = 32; c < 0x2200; c++)
                if (c < 0x100 || (c >= 0x2010 && c <= 0x206F) || c == 0x20AC || c == 0x2122)
                    letters.Append((char)c);
            asset.TryAddCharacters(letters.ToString(), out string missing);
            asset.name = "LilitaOne SDF";
            AssetDatabase.CreateAsset(asset, GameFontAssetPath);
            for (int i = 0; i < asset.atlasTextures.Length; i++)
            {
                var texture = asset.atlasTextures[i];
                texture.name = "LilitaOne Atlas " + i;
                texture.Apply(false, false);
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            asset.material.name = "LilitaOne Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            // Every letter is in the texture already: nothing is added while the game runs.
            asset.atlasPopulationMode = UnityEngine.TextCore.Text.AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(GameFontAssetPath, ImportAssetOptions.ForceUpdate);
            Debug.Log(
                $"ROAD_SWAY_FONT: {asset.characterTable.Count} letters, {asset.atlasTextures.Length} atlas"
            );
        }

        public static void EnsureShaders()
        {
            // Runtime-created car/world materials still need the Standard shader in player builds.
            var settings = AssetDatabase
                .LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")
                .FirstOrDefault();
            if (settings == null)
                return;
            var serialized = new SerializedObject(settings);
            var shaders = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (shaders == null)
                return;
            foreach (
                string name in new[]
                {
                    "Standard",
                    "RoadSway/Asphalt",
                    "RoadSway/HighwayLit",
                    "RoadSway/VehicleGlass",
                    "RoadSway/Foliage",
                    "Sprites/Default",
                    "RoadSway/SunsetSky",
                    "RoadSway/CarOutline",
                    "RoadSway/LampBeam",
                }
            )
            {
                var shader = Shader.Find(name);
                if (shader == null)
                    continue;
                bool found = false;
                for (int i = 0; i < shaders.arraySize; i++)
                    if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                        found = true;
                if (found)
                    continue;
                shaders.InsertArrayElementAtIndex(shaders.arraySize);
                shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = shader;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
