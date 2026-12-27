# AstroScape

AstroScape is an augmented reality card table for an astronomy museum, built with Unity and Vuforia for Android tablets and phones. Visitors place printed planet cards in front of the camera, guess what will happen, and then test the guess with the cards.

It was made as a student project for the Experiential Design module at Taylor's University.

**[Watch the final demo on YouTube](https://youtu.be/N4fbiir-VyE)** (4:27, English subtitles)

![AstroScape home screen](Presentation/MainMenu-Unity/TabletLandscape.png)

| Look inside Earth and the Sun | Move the Sun card to make day and night |
| --- | --- |
| ![Earth cut open with its four layers labelled](docs/images/inside.jpg) | ![Earth card lit from the side by the Sun card](docs/images/sunlight.jpg) |
| **Guess where you can jump higher** | **Answer the quiz with cards** |
| ![Two figures jumping on Earth and Mars](docs/images/jump.jpg) | ![Quiz panel confirming that Mercury is closest to the Sun](docs/images/quiz.jpg) |

## What visitors can do

- **Explore one card.** Move, spin, and resize a 3D planet, then open its facts.
- **Look inside.** Cut open Earth or the Sun to see its layers at real proportions.
- **Make day and night.** Add the Sun card, and it lights the planets around it.
- **Compare two planets.** Guess, watch, and check the result in four Planet Lab experiments: jump height, day length, year length, and size.
- **Take the quiz.** Answer three questions about distance from the Sun by placing cards on the table.

## Requirements

| Component | Version |
| --- | --- |
| Unity | 6.3 LTS, `6000.3.23f1` |
| Render pipeline | Universal Render Pipeline 17.3.0 |
| AR SDK | Vuforia Engine 11.4.4, installed from the local `.tgz` package |
| Input | Input System 1.20.0 |
| Device | Android 10 (API 29) or later, ARM64, supported by Vuforia |

Install Git LFS before cloning so that binary assets and the Vuforia package download correctly:

```sh
git lfs install
git clone https://github.com/zed1902209846-dotcom/Experiential-Design.git
cd Experiential-Design
git lfs pull
```

Open the cloned folder in Unity `6000.3.23f1` and let package resolution and asset import finish. Android builds also need the Android Build Support module, SDK, NDK, and OpenJDK from Unity Hub.

## Run the app

1. Open `Assets/Scenes/App/MainMenuScene.unity`, the first scene in the build.
2. Tap **Start scanning** to enter `ScanScene`.
3. Fit one whole planet card inside the scanner frame. Tap the planet for its facts.
4. Place a second planet card next to the first, with both in view. Planet Lab opens at the bottom.
5. Pick an answer, start the experiment, and read the explanation. Tap **Try again** for another round or **End experience** to return to the home screen.

AR recognition needs a compatible Android device or a webcam configured for Unity Play Mode. The editor's tracking simulation exercises the interaction logic, but it does not replace testing with printed cards.

### The cards

The app recognizes a set of 60 mm wide printed cards: the eight planets, the Sun, and a Solar System overview. The Sun and Neptune are printed on two sides of the same card, so they cannot be on the table together.

Venus uses the `venus` target in `Assets/StreamingAssets/Vuforia/ARSolarsystem.xml`. The other nine targets use `SolarCards.xml` in the same folder. Reference images of the targets are in `Assets/Editor/Vuforia/ImageTargetTextures`.

## Explore

`ScanScene` tracks up to five cards at once. A star guide demonstrates scanning, dragging, and pinching on each visit to the scanner. The **?** button opens the instructions at any time.

| Action | Result |
| --- | --- |
| Tap a planet or its name | Open its facts |
| Drag with **Move** selected (default) | Slide the planet a short distance away from its card |
| Drag with **Spin** selected | Turn the planet; automatic rotation pauses during the drag |
| Pinch with two fingers | Resize the planet between 0.5 and 3 times its starting size |
| Tap **Back to card** | Return a moved planet to its card |

Dragging does not open the facts. After a pinch, lift and press again to start a new drag.

### Facts drawer

Tapping a planet opens a drawer that stays fixed on the screen, so tracking noise does not shake the text. In portrait it sits near the bottom. In landscape it opens on the opposite side from the planet.

- **Collapsed:** the planet's name, a tagline, and three highlights, such as "1,300 Earths could fit inside" for Jupiter.
- **Expanded:** tap **More facts** or swipe up to read the full profile, then scroll. Tap **Show less** to collapse it.
- **Several planets:** each tracked card gets a page, in the same left-to-right order as on the table. Swipe left or right to switch.
- **With Planet Lab:** the lab shrinks to a **Planet Lab** button while the drawer is open. Tap it to return to the lab.

### Look inside Earth and the Sun

The Earth and Sun drawers have a **See inside** button. The planet turns toward the camera, a quarter slice lifts away, and numbered labels appear from the surface inwards. Tap a label for a one-line explanation. Tap **Surface** to close the cutaway.

| Body | Layers, from outside to center |
| --- | --- |
| Earth | Crust, mantle, outer core (from 55% of the radius), inner core (from 19%) |
| Sun | Photosphere, convective zone (from 70%), radiative zone (from 25%), core |

The boundaries follow real proportions. The crust and photosphere are less than 1% of the radius in reality, so they are drawn thicker, and their explanations say so.

### Sunlight

When the Sun card is on the table with at least one planet, the general lighting dims and each planet is lit from the direction of the Sun card. Moving either card moves the day side. Each planet has its own light on its own rendering layer, so light meant for one planet does not reach the night side of its neighbor.

## Planet Lab

Planet Lab compares two planets. Every experiment follows the same three steps: guess, watch, and see why.

| Tab | Question | What visitors watch |
| --- | --- | --- |
| **Jump** | Where can you jump higher? | A figure on each planet jumps at the same takeoff speed |
| **Spin** | Which planet has a shorter day? | Both planets spin at their true relative speeds; Venus spins backwards |
| **Orbit** | Which planet has a shorter year? | Both planets circle the Sun; orbit speeds are to scale, distances are not |
| **Size** | Which planet is bigger? | Both planets change to their true relative diameters |

Results stay hidden until the demonstration ends, and the guess, tab, and planets are locked while it runs. Changing the pair or losing one of its cards starts a new round. In **Orbit**, the planets circle the Sun card if it is on the table, or a small stand-in Sun if it is not.

With three or more cards on the table, the lab starts folded so that it does not cover them. Tap **Planet Lab** to open it. With three or more planets, tap **Pick two** and then two planets or name labels to choose a pair, or use the arrows inside the lab.

### Physics model

Both figures use the same initial upward speed, approximately **3.13 m/s**, with constant gravity and no air resistance:

```text
height at time t  = max(0, v*t - 0.5*g*t²)
peak height       = v² / (2*g)
total flight time = 2*v / g
```

This gives a peak of about **0.50 m on Earth** and **1.32 m on Mars**. Playback runs at **0.45× speed** to make the difference easier to see.

Gravity values come from the [NASA Planetary Fact Sheet](https://nssdc.gsfc.nasa.gov/planetary/factsheet/index.html?level=1). They use equatorial gravity including rotation, with a 1-bar reference level for the giant planets; see the [fact sheet notes](https://nssdc.gsfc.nasa.gov/planetary/factsheet/planetfact_notes.html). Jupiter, Saturn, Uranus, and Neptune have no solid ground, so their jumps are hypothetical. The model illustrates gravity; it does not predict how high a person could really jump.

## Quiz

Tap **Quiz** at the top of the scanning screen to start, and **Explore** to go back. Planet Lab is hidden during the quiz.

1. Place the **Sun** card and keep it in view.
2. Read the question, then place one planet card next to the Sun.
3. Hold the card still for about 0.8 seconds. A check or cross appears with a short explanation.
4. After a wrong answer, use the "too close" or "too far" hint to try once more. A second wrong answer reveals the correct planet.

Each round asks for the closest planet (Mercury), the second farthest (Uranus), and the third farthest (Saturn). Neptune is never the answer because it is on the back of the Sun card.

Only cards placed after a question appears count. To submit the same card again, lift it for more than about a second and put it back.

## Android build

Switch the active platform to Android in Build Profiles, then use Unity's normal build workflow or the project menu:

```text
Solar System > Setup > Step6 Build Android APK
```

The menu command applies the Android player settings and writes `Builds/Android/ARSolarSystem.apk`, with a build log beside it. Builds are not committed to this repository.

The app has two scenes, `MainMenuScene` and `ScanScene`. It rotates between portrait and landscape and adapts its layout to phones and tablets. `ScanScene` keeps the screen awake and restores the device's sleep setting when it closes.

## Project layout

```text
Assets/
  Scenes/App/          MainMenuScene and ScanScene
  Scripts/AR/          Tracking, gestures, lighting, facts drawer, Planet Lab, and quiz UI
  Scripts/App/         Scene navigation
  Scripts/Data/        Planet facts, experiment values, interior layers, and quiz rules
  Scripts/UI/          Home screen
  Scripts/Editor/      Scene setup, tracking simulation, and Android build tools
  Tests/EditMode/      EditMode tests
  Data/                Celestial-body ScriptableObject assets
  UI/                  Home screen artwork and icons
  Prefabs/             Reusable models, including Saturn's rings
  Resources/           Runtime UI art, fonts, cutaway assets, and Vuforia configuration
  StreamingAssets/     Vuforia tracking databases (.dat / .xml)
  Settings/            URP and quality settings
  Inguz Media Studio/  Third-party planet meshes, textures, and materials
Presentation/          Proposal, reports, UI designs, and video materials
docs/images/           Screenshots used in this README
```

Good places to start reading:

| Script | Role |
| --- | --- |
| `ScanController` | Receives tracking updates and turns the activities on and off |
| `CardTrackingFilter` | Confirms cards and rejects duplicate detections |
| `ScanPlanetContent` | Creates and centers each planet model |
| `PlanetTapTarget`, `PlanetPinchScale` | Tap, move, spin, and resize gestures |
| `PlanetInfoDrawer` | Facts drawer |
| `PlanetCutaway`, `PlanetLayers` | Interior views and their data |
| `ARSceneLighting` | Default lighting and Sun card lighting |
| `GravityJumpComparison`, `PlanetLab` | Planet Lab panel, animations, values, and rules |
| `SunQuizMode`, `SunQuiz` | Quiz card detection, panel, questions, and rules |
| `ScanStyle` | Shared colors, fonts, and layout for the scanning screen |

### Card tracking

A card must stay in view for about 0.3 seconds before its planet appears. In Explore, a confirmed card may disappear for 0.2 seconds, for example behind a hand, without being removed. The quiz removes lost cards immediately. If two detections share one location, the first confirmed card wins.

To check tracking on a device, look for `[CardScan]` in the Android Unity logs. It records confirmed cards and rejected duplicates.

## Tests and limitations

Run the EditMode tests from **Window > General > Test Runner > EditMode**. They cover the physics and experiment rules, quiz rules, planet data, card confirmation and overlap filtering, planet selection, Sun light calculations, cutaway timing, and screen layouts.

The tests do not cover camera tracking or touch on a real device. The demo video shows the app running on an Android tablet with the printed cards. Before a museum installation, test it again on the chosen devices and under the exhibition lighting.

## Repository notes

- `.tgz`, `.fbx`, `.psd`, and `.mp4` files, among others, are stored in Git LFS.
- `Assets/Resources/VuforiaConfiguration.asset` contains a client-visible Vuforia license key. Use your own key for any deployment.
- [MCP for Unity](https://github.com/CoplayDev/unity-mcp) is referenced in `Packages/manifest.json` as optional editor tooling. The Android app does not need it.
- Planet models come from *The Amazing Solar System* by Inguz Media Studio. The Baloo 2 and Nunito fonts use the SIL Open Font License. Third-party assets keep their original ownership and license terms.
