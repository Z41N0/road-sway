<h1 align="center">
  <img src=".github/media/title.png" width="800" alt="Road Sway">
</h1>

<p align="center">
  An endless highway drive for Android. Tilt your phone to change lanes and get through the traffic.<br>
  Made with C# and Unity.
</p>

<p align="center">
  <a href="https://z41n0.itch.io/road-sway"><b>Get it on itch.io</b></a>
</p>

<p align="center">
  <img src=".github/media/gameplay.gif" width="280" alt="Road Sway gameplay: the yellow sports car changes lanes between other cars on a three-lane highway">
</p>

## How to play

You start at 120 km/h and keep getting faster, and the traffic gets closer together. Hit another
car and the run is over. If you last several minutes, it starts to get dark.

| | Phone | PC (in Unity) |
|---|---|---|
| Change lanes | Tilt left or right and hold it there | `A` / `D` or the arrow keys, one lane per press |
| Middle lane | Hold the phone level | One press back |
| Pause | Pause button | `P` or `Esc` |

You need a 64-bit phone with Android 8 or newer. The game works offline and has no ads. Your best
distance is saved on your phone. There is no online leaderboard yet.

<p align="center">
  <img src=".github/media/shot4.png" width="200" alt="Road Sway screenshot">
  <img src=".github/media/shot3.png" width="200" alt="Road Sway screenshot">
  <img src=".github/media/shot2.png" width="200" alt="Road Sway screenshot">
  <img src=".github/media/shot1.png" width="200" alt="Road Sway screenshot">
</p>

## Building from source

1. Clone this repo.
2. Open the `Car Game` folder in Unity 6000.5. Unity asks to upgrade the project the first time.
3. Choose **ROAD SWAY > Open Game** and press Play.

## Project layout

| Folder | What's in it |
|---|---|
| `Car Game/Assets/RoadSway` | The game: scripts, shaders, models, sounds and the scene |
| `Tests/RoadSway.CoreTests` | Tests for the traffic, steering and difficulty rules. They run without Unity |
| `Tools` | Python scripts that make the car and roadside models, textures, sounds, icon and title |
| `Branding-Source` | The pictures the app icon is made from |

[DEVELOPMENT.md](DEVELOPMENT.md) explains how the game works, where to change things, and how to
build and test it.

## Licences of files made by others

- [Lilita One](Car%20Game/Assets/RoadSway/Fonts/LilitaOne-OFL.txt) font, SIL Open Font License
- Liberation Sans font, SIL Open Font License
- Google Play Games plugin and External Dependency Manager, Apache License 2.0
- TextMesh Pro essentials, from Unity
