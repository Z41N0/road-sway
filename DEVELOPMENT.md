# Working on Road Sway

Notes on how the game works, where things are, and how to build and test it. `Signing/`, `GooglePlay/`, `Builds/` and `BuildWorkspace/` are only on my computer and are not in this repo.

An endless highway racing game for phones (portrait). You drive a yellow sports car through steady traffic and **tilt the phone** to change lanes. Your speed keeps rising, so the traffic comes faster and faster until you crash.

Made with **Unity 6000.5** (Built-in Render Pipeline, UI Toolkit).

---

## How the game works

| | |
|---|---|
| **Steering** | The car goes where the phone points: hold it level for the middle lane, tilt left or right (about 12°) and hold it there for a side lane. Level always means the real horizontal (the phone's left-right edge flat), so a phone that is already tilted when a run starts puts the car in that side lane. On a PC, use A/D or the arrow keys. |
| **Traffic** | Every other car drives on its own. Cars come in rows (one car, or two side by side), always with a way through and room to change lanes. No lane stays empty for long, so there is never a dull stretch. Now and then a driver changes lanes (into the emptier lane), but never when the player is close: every lane change is over at least 1 s before the player gets there. |
| **Difficulty** | Your speed pulls away quickly (120 to about 160 km/h in 10 s) and then climbs towards 290 km/h. Rows come closer together (every 2.1 s at the start, about every 1.1 s after four minutes), more rows are pairs, and the tightest gaps shrink from 1.4 s to 0.8 s of driving. In the difficulty report a beginner lasts about 45 s, an average player 75 s, a good one over 2 min and an expert about 4.5 min. |
| **Crash** | Slow motion, sparks, the car spins, the other cars' lamps go out, then the results card shows your distance and best distance. |
| **First run** | The road stops in front of the first car and an animated tilting phone (no text) shows what to do. |
| **Leaderboard** | LEADERBOARD on the home screen: the top 10 players and your place, through Google Play Games (free). It handles being offline or signed out, and sends your best distance whenever it improves. Connecting it to your game in Play Console: `GooglePlay/LEADERBOARD.md`. |
| **Look** | One cartoon style, matching the UI and the app icon. Every model is made by a script: `Tools/make_cars.py` (the yellow coupe and ten traffic vehicles in several colours each: taxi, SUV, hatchback, pickup, sedan, van, sports car, delivery truck, bus and semi-truck) and `Tools/make_roadside.py` (round leafy trees, bushes, rocks, grass, the barrier and the streetlight). Car windows are tinted blue glass in a dark frame. On phones everything gets bold cel shading, and cars get a dark outline in the same near-black as the buttons (`Shaders/CarOutline.shader`). Same-looking traffic cars are never placed within 90 m of each other, rear lamps brighten when a car brakes, and both road edge lines are yellow. The crash is cartoon too: a quick flash and shock ring at the hit, a dust poof, hot spark streaks, outlined car pieces, round tyre smoke and grey engine smoke curling up from the wrecked car. |
| **Sound** | All synthesised by `Tools/make_sounds.py` in the same bright cartoon style: a soft whoop for lane changes, a wooden bonk for a blocked tilt (near misses are silent; they only buzz), a real-sounding crash (thump, crumpling metal, glass, a metal scrape, a settling thud), button clicks, a new-record fanfare and an upbeat 128 BPM music loop (mixed for phone speakers). The engine and wind are made in `GameAudio`. |
| **Phones** | Vibration on lane changes, close passes and crashes; the graphics quality adjusts itself to keep 60 fps. The game paints the notch and status-bar strip black itself (newer Android versions make apps draw behind it). |

---

## Folders

```
Car Game/                  The Unity project. Open this folder in Unity to edit the game.
  Assets/RoadSway/         Everything that belongs to the game:
    Scenes/RoadSway.unity    The only scene. It holds one object with the RoadSwayGame script;
                             everything else is built by code when the game starts.
    Scripts/
      Game/                  RoadSwayGame (the main script: menu, driving, pause, results),
                             split into Steering, Crash and Camera files. GameAudio (sounds).
      Core/                  The rules of the game, plain C# with no Unity objects:
                             TrafficSimulation (cars and lanes), Difficulty (all tuning numbers),
                             TiltSteering, RoutePlanner, DayNightCycle, ...
      World/                 HighwayWorld (road, trees, lights, sky, cars), TrafficCarView,
                             CrashEffects (sparks and smoke).
      UI/                    GameUI (all screens), buttons, the distance badge, the tilt icon,
                             LoadingScreen. Styles are in Resources/GameUI.uss.
      Phone/                 Haptics (vibration), AdaptiveQuality (keeps 60 fps), CorePinning,
                             OnlineLeaderboard (Google Play Games) and PlayGamesIds.
    Editor/                  BuildTools (the "ROAD SWAY" menu in Unity: open the game, build)
                             and PlayGamesSetup (connects the leaderboard).
    Resources/               Files the game loads by name while running:
                             PlayerCar, TrafficCars and Roadside (3D models, each with a simple
                             "_Far" version for the distance), Sounds, Surfaces (road and grass
                             textures), Branding (logo, title).
    Shaders/                 Custom shaders (road, cars, trees, glass, sky).
    Fonts/                   Lilita One, the one font used for every text (free OFL licence).
                             Resources/LilitaOne SDF.asset is its ready-made font asset (ROAD SWAY >
                             Rebuild Game Font); the UI draws it with the standard text system,
                             because the advanced one shows the phone font on Android.
                             Liberation Sans is only kept for TextMesh Pro.
    Branding/                App icon images.
    Tests/Runtime/           AutoplayCapture: plays the game by itself for testing.
  Assets/TextMesh Pro/       Unity's standard text essentials (keep).
  Assets/GooglePlayGames/    Google's Play Games plugin for the leaderboard (v2.3.0, from Google).
  Assets/ExternalDependencyManager/  Helper that comes with that plugin.
  Assets/Plugins/Android/    Android build files: Play Games library (mainTemplate.gradle) and
                             the plugin's manifest folder.
Builds/                    Finished games: RoadSway-GooglePlay/*.aab (upload to Google Play),
                           RoadSway-Android/RoadSway.apk (phone test) and RoadSway-Windows.
GooglePlay/                Everything for the Play Store: step-by-step guide, store text,
                           privacy policy and store graphics. Start with GooglePlay/RELEASE-STEPS.md.
Signing/                   Your private upload key for Google Play (see Signing/README.md).
BuildWorkspace/            A copy of the Unity project used for building (it keeps Unity's large
                           cache). Captures/ holds test screenshots.
Tests/RoadSway.CoreTests/  Automatic tests for the game rules (no Unity needed).
Tools/                     Scripts that make the car and roadside models, the grass texture, the
                           app icon, the title image and the store graphics, and sync the build
                           workspace.
Branding-Source/           The gameplay shot the icon is made from (IconShot.png) and the icon art.
```

---

## Editing the game

1. Open the `Car Game` folder with Unity 6000.5.
2. Choose **ROAD SWAY > Open Game** and press Play.
3. Most tuning numbers are in one place:
   - **Speed, traffic density, gaps between cars:** `Scripts/Core/Difficulty.cs`
   - **Tilt angles, lane-change time, camera:** fields on the game object in the scene (or the top of `Scripts/Game/RoadSwayGame.cs`)
   - **Colours of the road, grass and cars:** `Scripts/World/HighwayWorld.cs` and `HighwayWorld.Cars.cs`
   - **Sky, sun and fog:** `Scripts/World/HighwayWorld.Lighting.cs`

> **Never change after publishing:** the app ID `com.roadsway.game` (`AppId` in `Editor/BuildTools.cs`)
> and the saved-data name `RoadSway.` (`Key` in `Scripts/Game/RoadSwayGame.cs`). The first makes a
> different app on Google Play, the second wipes every player's best distance and settings.
> The version number is also in `BuildTools.cs` (`Version`, and `VersionCode` +1 for every Play upload).

---

## Building

From the Unity menu: **ROAD SWAY > Build Google Play bundle (AAB)** (the file for Google Play, needs your upload key, see `GooglePlay/README.md`), **ROAD SWAY > Build Android APK (phone test)** or **ROAD SWAY > Build Windows**.

From the command line (uses the build workspace, which already has Unity's cache):

```
Unity.exe -batchmode -nographics -quit -projectPath "BuildWorkspace/UnityProject" -buildTarget Android -executeMethod RoadSway.Editor.BuildTools.BuildGooglePlay
Unity.exe -batchmode -nographics -quit -projectPath "BuildWorkspace/UnityProject" -buildTarget Android -executeMethod RoadSway.Editor.BuildTools.BuildAndroid
Unity.exe -batchmode -nographics -quit -projectPath "BuildWorkspace/UnityProject" -executeMethod RoadSway.Editor.BuildTools.BuildWindows
```

The results land in `BuildWorkspace/Builds/`; copy them to `Builds/`. After changing anything in `Car Game/Assets`, run `python Tools/sync_build_workspace.py` first (it copies the game and the plugin into the build workspace).

---

## Testing

**Game rules** (fast, no Unity):

```
dotnet run -c Release --project Tests/RoadSway.CoreTests -- --skip-long
dotnet run -c Release --project Tests/RoadSway.CoreTests -- all
```

`all` also runs the long tests: a perfect driver must never be trapped, and a human-like player model must survive about 30 s to 2 min.

**Difficulty report** (numbers for tuning `Difficulty.cs`, takes a few minutes):

```
dotnet run -c Release --project Tests/RoadSway.CoreTests -- report
```

It shows how often rows arrive, how many are pairs, how often the player must change lanes, how long a lane stays empty, and how long beginner, average, good and expert model players survive.

**Code compiles** (fast, no Unity): `dotnet build BuildWorkspace/UnityCompileCheck.csproj` (PC and editor code) and `dotnet build BuildWorkspace/UnityCompileCheckAndroid.csproj` (phone code with the Play Games plugin)

**The real game playing itself:** build with `RoadSway.Editor.BuildTools.BuildCaptureWindows`, then run

```
BuildWorkspace/Builds/RoadSway/RoadSway.exe -capture <folder> -captureSeconds 60 [-mobileProfile]
```

`-captureClock 750` starts the run at midnight (420 is dusk) to check the night look. It saves screenshots of every screen into the folder and writes frame times and errors to the log (`CAPTURE_COMPLETE ...`). `-mobileProfile` renders exactly like a phone; `-fakeNotch 0.05` pretends the top 5% of the screen is a notch.

---

## Remaking the artwork

```
python Tools/make_roadsway_icon.py     # app icon + loading-screen logo from Branding-Source/IconShot.png
                                       # (a car close-up: run the capture player with -captureHero 1)
python Tools/make_title_art.py         # the ROAD SWAY title image
python Tools/make_cars.py              # every car model (player car and traffic), needs no packages
python Tools/make_roadside.py          # trees, bushes, rocks, grass, barrier, streetlight (no packages)
python Tools/make_grass_texture.py     # the cartoon grass texture of the ground
python Tools/make_sounds.py            # every sound effect and the 60 s music loop (needs numpy)
python Tools/make_store_graphics.py <capture folder>   # Play Store icon, banner and screenshots
```

Both need Python with Pillow and numpy.
