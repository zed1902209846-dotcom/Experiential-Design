# AstroScape

An Android augmented reality learning app built with Unity and Vuforia. Scan physical planet cards to explore interactive 3D planets, read short profiles, and compare gravity through a shared jumping experiment. The project is being developed for hands-on learning in a museum setting.

## Requirements

| Component | Version |
| --- | --- |
| Unity | 6.3 LTS, `6000.3.23f1` |
| Render pipeline | Universal Render Pipeline 17.3.0 |
| AR SDK | Vuforia Engine 11.4.4, installed from the local `.tgz` package |
| Input | Input System 1.20 |
| Build target | Android |

Install Git LFS before cloning so that binary assets and the Vuforia package download correctly:

```sh
git lfs install
git clone https://github.com/zed1902209846-dotcom/Experiential-Design.git
cd Experiential-Design
git lfs pull
```

Open the cloned folder in Unity `6000.3.23f1` and allow package resolution and asset import to finish. Android builds require the Android Build Support module, SDK, NDK, and OpenJDK supplied through Unity Hub.

## Run the app

1. Open `Assets/Scenes/App/MainMenuScene.unity`, the first scene in Build Settings.
2. Tap **Start scanning** to enter `ScanScene`.
3. Place one whole planet card in the scanner frame. Tap the planet for its AR profile.
4. Place a different planet card next to the first, with both cards in view. The Gravity Lab opens at the bottom.
5. Pick an answer, start the experiment, and read the explanation after it finishes. Tap **End experience** to return to the home screen.

The home screen uses the illustration in `Assets/UI/HomeArtwork.png`. The artwork retains its aspect ratio, and the title, guide, and scan button adapt to the screen's safe area.

AR recognition requires a compatible Android device or a configured webcam in Unity Play Mode. Editor tracking simulations can exercise the interaction logic, but they do not replace testing physical cards on a phone.

## Planet interactions

`ScanScene` supports up to five different tracked cards at once. Each planet appears and disappears independently as its card is found or lost.

| Action | Result |
| --- | --- |
| Tap a planet or its name | Open its English AR information panel |
| Drag a planet with one finger | Rotate it; automatic rotation pauses during the drag |
| Release the drag | Resume automatic rotation |
| Pinch with two fingers | Resize the visible planet nearest the gesture center |
| Scroll an information panel | Read the rest of its profile |
| Tap a panel's close icon | Close that panel independently |

Dragging does not open the information panel. After a pinch, lift and press again to start a new rotation gesture.

### Readable information panels

The eight planets, Sun, and Solar System each have an Art-generated panel skin, stored in `Assets/Resources/UI/PlanetInfoPanels.png`. Titles and descriptions remain native Unity text so they can be laid out and scrolled independently of the artwork.

The panels are world-space Canvases at the planet's depth. They follow the cards on the left side of each planet and face the camera for reading. The layout avoids visible planets, jump trajectories, other panels, and the bottom lab. If the left side lacks space, the panel can shift up or down on that side or temporarily collapse to the planet's name. It reappears with its scroll position when space opens up. Losing tracking closes the panel.

Names, panels, and gravity figures share a stable center supplied by `ScanPlanetContent`. Imported visual geometry is centered before rotation, and a rotation-independent envelope controls placement. Rotating a planet or Saturn's rings therefore does not move the UI anchor. Moving a card and resizing a planet still update the anchor and its reserved space.

## Gravity Lab: guess, then jump

When two planet cards are tracked, a stick figure stands on each selected planet.

1. **Guess:** choose a planet name, or **=** for the same height.
2. **Jump:** tap **JUMP** to launch both figures simultaneously.
3. **Reveal:** after both figures land, see whether the prediction was correct, along with the peak heights and comparison.
4. **Repeat:** tap **AGAIN** to make a fresh prediction.

The interface uses short prompts and symbols. Heights and answers stay hidden before the reveal. Predictions and planet switching are locked during a jump. Changing the compared pair or losing a selected card resets the round; repeated tracking notifications for the same pair preserve it.

When three or more planet cards are tracked, use the arrows beside the question to change the compared pair. The lab stays centered at the bottom of the screen inside the device's safe area. On phones, the action button sits below the answer choices. On wider screens, it sits beside them, leaving more vertical space for the AR view. Planet labels and information panels avoid the lab and the projected jump trajectories.

### More experiments: day, year, and size

The tabs at the top of the lab panel switch between four experiments. All of them use the same guess, watch, reveal round, and each needs two planet cards.

| Tab | Question | What the visitor watches |
| --- | --- | --- |
| JUMP | Who jumps higher? | Both stick figures jump at once |
| DAY | Whose day is shorter? | Both planets spin at their true relative speeds; Venus spins backwards |
| YEAR | Whose year is shorter? | Both planets leave their cards and circle the Sun, the shorter year on the inner track; progress bars show the laps |
| SIZE | Which is bigger? | The larger planet grows a little and the smaller one shrinks to its true relative diameter |

Changing tab starts a fresh prediction; tabs are locked while a demonstration is running. In the YEAR experiment the planets circle the Sun card when it is on the table, and a small stand-in Sun placed between them otherwise. Orbit speeds are to scale; orbit distances are not. Planet sizes, positions, and spin speeds return to normal when the visitor taps **AGAIN**, changes tab, or changes the compared pair.

### Inside the Sun and Earth

The Sun and Earth information panels have a **SEE INSIDE** button. The planet turns its cut side toward the camera, then the quarter slice pushes out, lifts away and shrinks, revealing the layers inside. The layer labels then appear from the surface inwards. Tap a layer label for a one-line explanation. Tap **BACK TO SURFACE** or close the panel to fly the slice back into place; if the card leaves the view, the planet restores immediately. The timing is in `CutawayTimeline` (about 2.7 seconds to open, faster to close).

| Body | Layers (outside to centre) |
| --- | --- |
| Earth | Crust, mantle, outer core (from 55% of the radius), inner core (19%) |
| Sun | Photosphere, convective zone (from 70%), radiative zone (from 25%), core |

Layer boundaries use real proportions from `PlanetLayers`. The crust and photosphere are thinner than 1% of the radius in reality, so they are drawn thicker and their labels say so. The cutaway shells come from the asset pack's `EarthNucleus` and `SunNucleus` prefabs, registered in `Assets/Resources/Cutaway/PlanetCutaways.asset`. `PlanetCutaway` paints the cut-face texture at runtime and places the labels so they avoid other cutaways and planets.

### Tablets

On landscape screens (width at least 1.12 × height), the scan screen draws its overlay UI 1.45 times larger: the top bar, the EXPLORE | QUIZ switch, the quiz panel, the information panels and the cutaway labels. This keeps text and touch targets close to their phone size on a tablet. The switch sits under the BACK button, not beside the title, so it does not overlap the title on narrow phones. `LabSkin.TouchScale` holds the shared rule.

## Quiz mode: which planet is it?

Tap **QUIZ** in the top-right corner of the scanning screen to switch from free exploration to a three-question quiz about distance from the Sun. Tap **EXPLORE** to switch back; the Gravity Lab is hidden while the quiz runs.

1. Place the **Sun** card. The quiz waits for it before accepting answers.
2. Read the question, for example *Which planet is CLOSEST to the Sun?*
3. Place one planet card next to the Sun. A large check or cross appears with a short explanation.
4. A wrong answer gives a direction hint ("too close" or "too far"). After two wrong answers, the quiz reveals the correct planet.

A round asks for the closest planet, the farthest planet, and then a random planet from 2nd to 7th. Only cards placed after a question appears count as answers. A card must stay in view for about 0.8 seconds before it is judged, so sweeping cards past the camera does not trigger an answer. Lift a card for more than about a second, then place it again to resubmit it. `SunQuiz` contains the question bank and rules, and `SunQuizMode` handles card detection and the on-screen panel.

### Physics model

Both figures use the same initial upward speed, approximately **3.13 m/s**, with constant gravity and no air resistance:

```text
height at time t = max(0, v*t - 0.5*g*t²)
peak height      = v² / (2*g)
total flight time = 2*v / g
```

Playback runs at **0.45× speed** to make the difference easier to observe. Both jumpers use a shared visual height scale; the displayed planet sizes are not proportional to their real diameters.

For example, this launch produces a peak height of approximately **0.50 m on Earth** and **1.32 m on Mars**. Lower gravity produces a higher jump and a longer flight at the same launch speed.

Gravity values come from the [NASA Planetary Fact Sheet](https://nssdc.gsfc.nasa.gov/planetary/factsheet/index.html?level=1). They use equatorial gravity including rotation, with a 1-bar atmospheric reference level for giant planets; see the [NASA fact sheet notes](https://nssdc.gsfc.nasa.gov/planetary/factsheet/planetfact_notes.html).

Jupiter, Saturn, Uranus, and Neptune have no solid ground to stand on. Their jump comparisons are hypothetical demonstrations at the stated reference level, which the interface notes. The Sun and Solar System overview cards do not participate in the planet gravity comparison. This idealized experiment illustrates gravity rather than predicting a person's real jumping ability.

## Android build

Switch the active platform to Android in Unity's Build Profiles and confirm that the required scenes are enabled. Use Unity's Build / Build and Run workflow, or the project menu:

```text
Solar System > Setup > Step6 Build Android APK
```

The build includes two scenes: `MainMenuScene` and `ScanScene`. The shared `ScanScene` handles every card and the multi-card activities.

The individual planet scenes in `Assets/Scenes/App` (Earth, Venus, Mercury, Mars, Jupiter, Saturn, Uranus, Neptune, Sun, and Solar System; the Earth scene's filename is `Eearth.unity`) are kept in the project but are not part of the build, because no screen in the app navigates to them. Add them back in Build Profiles together with a menu entry if they are needed.

`ScanScene` keeps the screen awake while it is open and restores the device's sleep setting when the visitor leaves it.

## Project layout

```text
Assets/
  Scenes/App/          Home, scanning, and individual planet scenes
  Scripts/AR/          Tracking, gestures, annotations, layout, and Gravity Lab
  Scripts/App/         Scene navigation
  Scripts/Data/        Planet descriptions, statistics, and gravity data
  Scripts/UI/          Home screen and other UI controllers
  Scripts/Editor/      Scene generation, repair, and Android build tools
  Tests/EditMode/      EditMode tests for the gameplay and layout logic
  Data/                Celestial-body ScriptableObject assets
  UI/                  Home artwork and UI textures
  Resources/           Runtime panel atlas, figure material, and Vuforia configuration
  StreamingAssets/     Vuforia tracking databases (.dat / .xml)
  Settings/            URP and quality settings
  Prefabs/             Reusable models, including Saturn's rings
  Inguz Media Studio/The Amazing Solar System/
                       Third-party planet meshes, textures, and materials
```

Main interaction entry points:

- `ScanController` routes tracking updates and activates the activities.
- `ScanPlanetContent` creates and centers models and provides stable display bounds.
- `PlanetAnnotations` and `PlanetPanelLayout` place readable names and profiles.
- `PlanetTapTarget` and `PlanetPinchScale` handle rotation, taps, and resizing.
- `GravityJumpComparison` coordinates the lab panel, the four experiments, and their animations.
- `PlanetLab` holds each experiment's values, winner rule, and wording; `LabSkin` draws the panel's rounded shapes.
- `GravityGuessRound` manages the guess/jump/reveal state.
- `PlanetGravity` contains the gravity values and jump equations.

## Validation and limitations

EditMode tests in `Assets/Tests/EditMode` cover the gravity values and jump equations, the guess/jump/reveal state machine (including ties and replay), target-name lookup, and panel and label placement. Run them from **Window > General > Test Runner > EditMode**.

Tracking-loss resets, pair selection, stable anchors during rotation, and home-screen navigation are not covered by automated tests. Final museum deployment still requires device testing for camera tracking, printed-card quality, touch usability, screen sizes, and performance under exhibition lighting.

## Repository notes

- Large binary packages and assets such as `.tgz`, `.fbx`, and `.psd` use Git LFS.
- Unity-generated folders, build output, debug symbols, and local build backups are excluded from version control and regenerated as needed.
- `Assets/Resources/VuforiaConfiguration.asset` contains a client-visible Vuforia license key. Use your own license for deployment and review its exposure and usage limits before distributing the project.
- The project references [MCP for Unity](https://github.com/CoplayDev/unity-mcp) through `Packages/manifest.json` for editor tooling. It is optional for app development and is not required to run the built Android app.
- Third-party assets retain their original ownership and licensing requirements.
