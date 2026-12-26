#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace RoadSway.Editor
{
    /// <summary>Connects the game to Google Play Games (the leaderboard).
    /// Play Console gives you a small XML file ("Get resources" on the Leaderboards page); save it
    /// as GooglePlay/play-games-resources.xml and this tool reads the game's ID and the
    /// leaderboard's ID from it. The Google Play build runs it by itself, so after saving the file
    /// once, every build is connected. See GooglePlay/LEADERBOARD.md.</summary>
    public static class PlayGamesSetup
    {
        const string IdsFile = "Assets/RoadSway/Scripts/Phone/PlayGamesIds.cs";

        [MenuItem("ROAD SWAY/Set up Google Play Games")]
        public static void SetUpFromMenu()
        {
            Apply(out string message);
            EditorUtility.DisplayDialog("Google Play Games", message, "OK");
        }

        const string GradleFile = "Assets/Plugins/Android/mainTemplate.gradle";
        const string GamesLibrary =
            "    implementation 'com.google.android.gms:play-services-games-v2:22.1.0' // Google Play Games (leaderboard)";

        /// <summary>Reads GooglePlay/play-games-resources.xml (if it exists) and sets up the
        /// project. Returns false with a reason if the file is missing or not valid; then the
        /// leaderboard is switched off and Google's Play Games library is left out of the build
        /// (it would look for a game ID the moment the app opens).</summary>
        public static bool Apply(out string message)
        {
            bool connected = Connect(out message);
            if (!connected)
                SetLeaderboardId("");
            UseGamesLibrary(connected);
            return connected;
        }

        static bool Connect(out string message)
        {
            string file = FindResourcesFile();
            if (file == null)
            {
                message =
                    "GooglePlay/play-games-resources.xml was not found, so the leaderboard stays "
                    + "switched off. See GooglePlay/LEADERBOARD.md.";
                return false;
            }
            string xml = File.ReadAllText(file);
            string appId = ReadString(xml, "app_id");
            string leaderboard = Regex
                .Matches(xml, "<string\\s+name=\"leaderboard_[^\"]*\"[^>]*>([^<]+)</string>")
                .Cast<Match>()
                .Select(m => m.Groups[1].Value.Trim())
                .FirstOrDefault();
            string package = ReadString(xml, "package_name");
            if (string.IsNullOrEmpty(appId) || !Regex.IsMatch(appId, "^[0-9]{6,}$"))
            {
                message = "No valid app_id in " + file;
                return false;
            }
            if (string.IsNullOrEmpty(leaderboard))
            {
                message =
                    "No leaderboard in " + file + ". Create the leaderboard in Play Console first.";
                return false;
            }
            if (!string.IsNullOrEmpty(package) && package != BuildTools.AppId)
            {
                message =
                    "The file is for " + package + " but the game is " + BuildTools.AppId + ".";
                return false;
            }

            // The Google plugin writes the game's ID into its files and the Android manifest.
            var setup = Type.GetType(
                "GooglePlayGames.Editor.GPGSAndroidSetupUI, Google.Play.Games.Editor"
            );
            var perform = setup?.GetMethod(
                "PerformSetup",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string), typeof(string), typeof(string) },
                null
            );
            if (perform == null)
            {
                message = "The Google Play Games plugin is missing from the project.";
                return false;
            }
            if (!(bool)perform.Invoke(null, new object[] { null, appId, null }))
            {
                message =
                    "The Google Play Games plugin could not finish the setup (see the Console).";
                return false;
            }

            // Newer Android build tools refuse the old "package" attribute that the plugin writes
            // into its manifest (the namespace is set in that folder's build.gradle instead).
            const string manifest =
                "Assets/Plugins/Android/GooglePlayGamesManifest.androidlib/AndroidManifest.xml";
            if (File.Exists(manifest))
            {
                string text = File.ReadAllText(manifest);
                string fixedText = Regex.Replace(text, @"\s+package=""[^""]*""", "");
                if (fixedText != text)
                    File.WriteAllText(manifest, fixedText);
            }

            SetLeaderboardId(leaderboard);
            message =
                "Google Play Games is set up (game "
                + appId
                + ", leaderboard "
                + leaderboard
                + ").";
            Debug.Log("ROAD_SWAY_PLAY_GAMES " + message);
            return true;
        }

        /// <summary>Writes the leaderboard's ID into Scripts/Phone/PlayGamesIds.cs ("" = off).</summary>
        static void SetLeaderboardId(string leaderboard)
        {
            string ids = File.ReadAllText(IdsFile);
            string updated = Regex.Replace(
                ids,
                "BestDistanceLeaderboard = \"[^\"]*\"",
                "BestDistanceLeaderboard = \"" + leaderboard + "\""
            );
            if (updated == ids)
                return;
            File.WriteAllText(IdsFile, updated);
            AssetDatabase.ImportAsset(IdsFile);
        }

        /// <summary>Adds or removes Google's Play Games library in the Android Gradle file.</summary>
        static void UseGamesLibrary(bool use)
        {
            if (!File.Exists(GradleFile))
                return;
            var lines = File.ReadAllLines(GradleFile).ToList();
            lines.RemoveAll(line => line.Contains("play-services-games-v2"));
            if (use)
            {
                int at = lines.FindIndex(line => line.Contains("implementation fileTree"));
                lines.Insert(at + 1, GamesLibrary);
            }
            File.WriteAllText(GradleFile, string.Join("\n", lines) + "\n");
        }

        /// <summary>True when Scripts/Phone/PlayGamesIds.cs holds a leaderboard ID (read from the
        /// file, because Apply may have just rewritten it during this build).</summary>
        static bool LeaderboardConnected()
        {
            return File.Exists(IdsFile)
                && !File.ReadAllText(IdsFile).Contains("BestDistanceLeaderboard = \"\"");
        }

        /// <summary>Without the leaderboard the game never goes online, so the Android build
        /// leaves out the Internet permission that Unity adds by itself.</summary>
        class InternetPermission : UnityEditor.Android.IPostGenerateGradleAndroidProject
        {
            public int callbackOrder => 0;

            public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
            {
                if (LeaderboardConnected())
                    return;
                string manifest = Path.Combine(
                    unityLibraryPath,
                    "src",
                    "main",
                    "AndroidManifest.xml"
                );
                if (!File.Exists(manifest))
                    return;
                string text = File.ReadAllText(manifest);
                const string internet = "android.permission.INTERNET";
                string removed =
                    "<uses-permission android:name=\"" + internet + "\" tools:node=\"remove\" />";
                text = Regex.Replace(
                    text,
                    "<uses-permission\\s+android:name=\"" + Regex.Escape(internet) + "\"[^>]*/>",
                    ""
                );
                if (!text.Contains("xmlns:tools="))
                    text = text.Replace(
                        "<manifest ",
                        "<manifest xmlns:tools=\"http://schemas.android.com/tools\" "
                    );
                int at = text.IndexOf("<application");
                text = text.Insert(at, removed + "\n  ");
                File.WriteAllText(manifest, text);
                Debug.Log("ROAD_SWAY_PLAY_GAMES leaderboard off: Internet permission removed");
            }
        }

        static string ReadString(string xml, string name)
        {
            var match = Regex.Match(xml, "<string\\s+name=\"" + name + "\"[^>]*>([^<]+)</string>");
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        /// <summary>Looks for GooglePlay/play-games-resources.xml in the folders above the project.</summary>
        static string FindResourcesFile()
        {
            var folder = new DirectoryInfo(
                Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
            );
            for (int i = 0; i < 4 && folder != null; i++, folder = folder.Parent)
            {
                string path = Path.Combine(
                    folder.FullName,
                    "GooglePlay",
                    "play-games-resources.xml"
                );
                if (File.Exists(path))
                    return path;
            }
            return null;
        }
    }
}
#endif
