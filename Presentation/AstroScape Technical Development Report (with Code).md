# AstroScape — Technical Development Report

**A card-based augmented reality learning application for an astronomy museum**

- **Module:** Experiential Design | MMD60204 / MMD61604
- **Authors:** LIU YAO (0377388) · WANG HANXIAO (0383360)
- **Platform & Stack:** Unity 6000.3.23f1 | Vuforia Engine 11.4.4 | Universal Render Pipeline 17.3 | Android
- **Date:** November 2026

---

## Abstract

AstroScape is a card-based augmented reality learning application designed for an astronomy museum. Visitors scan printed cards to display rotating 3D models in the camera view. The application uses Unity 6000.3.23f1, Vuforia Engine 11.4.4 and the Universal Render Pipeline.

Stage 1 established a single-card pipeline. The team replaced Model Targets on smooth plastic spheres with printed Image Targets, then built separate scenes to test recognition, model placement and an educational interface. Editor verification confirmed the calibrated 30 mm model size on a 60 mm target across the ten per-card scenes.

Stage 2 consolidates scanning into one shared scene for ten cards and supports up to five simultaneous targets. The visitor practises two touch gestures, opens a world-space planet profile and scans a second planet to make a prediction. Four experiments compare jump height, day length, year length and diameter using a Predict–Observe–Explain structure. Placing the Sun card beside tracked planets dynamically controls their day–night lighting direction.

At commit `159da6d`, the Unity EditMode suite passed all 61 automated tests across target lookup, kinematics, round state, spatial layout, pinch selection and Sun-lamp geometry. Separate Play Mode checks used simulated card tracking and input to exercise the full museum flow. Recognition with printed cards on a physical tablet, device performance and visitor outcomes remain pending verification.

**Keywords:** augmented reality, Unity, Vuforia, Image Targets, museum learning, solar system, Predict–Observe–Explain.

---

## Contents

1. [Introduction](#1-introduction)
2. [Requirements and technology stack](#2-requirements-and-technology-stack)
3. [Iterative design and system architecture](#3-iterative-design-and-system-architecture)
4. [Vuforia target database development](#4-vuforia-target-database-development)
5. [AR scene construction and model lifecycle](#5-ar-scene-construction-and-model-lifecycle)
6. [Physical-scale calibration](#6-physical-scale-calibration)
7. [User interface and educational content](#7-user-interface-and-educational-content)
8. [Technical challenges and resolutions](#8-technical-challenges-and-resolutions)
9. [Verification and results (Stage 1)](#9-verification-and-results)
10. [Museum prototype (Stage 2)](#10-museum-prototype-stage-2)
11. [Limitations and future work](#11-limitations-and-future-work)
12. [Conclusion](#12-conclusion)
- [References and asset attribution](#references-and-asset-attribution)
- [Appendix A. Implementation components (Stage 1)](#appendix-a-implementation-components-stage-1)
- [Appendix B. Release checklist (Stage 1)](#appendix-b-release-checklist)
- [Appendix C. Stage 2 component and listing reference](#appendix-c-additional-material)
- [Appendix D. Gameplay screenshots](#appendix-d-gameplay-screenshots)

---

## 1. Introduction

### 1.1 Background and motivation

The solar system is usually taught with static diagrams or physical demonstration models. These show the order and appearance of the planets, but a learner cannot do much with them beyond looking. With augmented reality, a digital object can be attached to a physical card, viewed from any angle and paired with information about what the learner is looking at.

The idea came from a physical solar-system teaching model (Figure 1). Its spatial layout made it easy to understand at a glance, but as a fixed object it could not carry detailed information or respond to the user. We set out to keep the tangible part of that experience and add the digital part through a mobile AR application.

![Figure 1. The physical solar-system teaching model that the project started from.](report_assets/fig01.jpg)
*Figure 1. The physical solar-system teaching model that the project started from.*

### 1.2 Project aim

The aim is an AR learning tool in which each printed card is the physical interface to one celestial body. Recognising a card should produce a correctly scaled, rotating model and give direct access to educational content and comparative inquiry, with no deep menu hierarchy in between.

### 1.3 Objectives

- Track printed cards reliably on a mobile device.
- Display a rotating 3D model anchored to the recognised card.
- Keep a consistent physical-scale relationship between every card and its model.
- Present structured facts and explanations on a readable profile card, and support multi-card comparison in the museum build.
- Use a repeatable scene and component structure so that tracking, scaling, layout and domain rules can be tested independently.
- Package the application for Android and record which hardware and visitor tests remain outstanding.

### 1.4 Development stages

This report covers two stages of the same project, along with key C# excerpts (`Listings 1–9`) illustrating how the underlying architecture works in code.

**Stage 1**, the single-card build, is documented in Sections 2 to 9. Its user flow is: log in, open the main menu, start exploration, scan a printed card, watch the anchored model rotate, tap `INFO`, read the knowledge card, then close the panel and return to AR. Planet tabs inside the information panel let the user move between bodies without rescanning.

**Stage 2** is the AstroScape museum prototype documented in Section 10. It removes sign-in, consolidates scanning into one shared scene, tracks up to five printed cards at once and introduces a two-card Predict–Observe–Explain lab plus Sun-card directional lighting. Sections 2–9 retain the Stage 1 implementation and calibration record while noting where core scripts (`ScanPlanetContent`, `ScanController`) were generalised for Stage 2.

---

## 2. Requirements and technology stack

### 2.1 Functional requirements

The application must recognise a printed target and instantiate only the content that belongs to it. The model stays visible while direct tracking is valid and is hidden when tracking is lost. In Stage 1, the `INFO` control becomes available after recognition, and opening or closing the knowledge card must not destroy the AR content. In Stage 2, recognition also drives world-space profiles, multi-card comparison and dynamic lighting. Educational text and planetary constants come from structured C# data classes (`PlanetData`, `PlanetStats`, `PlanetGravity`, `PlanetLab`) rather than hard-coded UI labels.

### 2.2 Technical environment

| Component | Technology or configuration |
| --- | --- |
| Engine | Unity `6000.3.23f1` (Unity 6.3 LTS) |
| Rendering | Universal Render Pipeline (URP) `17.3.0` |
| AR tracking | Vuforia Engine `11.4.4` (local `.tgz` package) |
| Input | Unity Input System `1.20.0` |
| Target platform | Android, portrait orientation, `1080 × 1920` design resolution |
| Build settings | IL2CPP, ARM64, OpenGLES3, minimum SDK 29 (Android 10) |
| Models and card artwork | Inguz Media Studio, *The Amazing Solar System* |
| AR target type | Printed Image Targets (`60 mm` width) stored in device databases |
| Scripting configuration | `VUFORIA_ENABLED` for Standalone and Android |

Vuforia is integrated through a local package reference (`file:com.ptc.vuforia.engine-11.4.4.tgz`). The configuration holds a valid development licence key and switches delayed initialisation off. Stage 1 allowed one simultaneous image target to match its single-card design; Stage 2 raises `Max Simultaneous Tracked Images` to five for multi-card museum interaction.

### 2.3 Visual and asset constraints

The interface uses a dark space theme: background `#0B1210`, accent green `#2E9E5B` and a muted grey-green `#4A5D55` (extended with high-contrast cyan and gold accents in the Stage 2 comparison lab). The printed cards and the information panels share artwork so that physical cards and on-screen content read as parts of one exhibit. The 3D meshes and base textures come from the asset pack; our engineering work covers AR target integration, scene generation, physical-scale normalisation, touch gestures, spatial UI layout, Sun-card lighting, comparative experiments and automated testing.

---

## 3. Iterative design and system architecture

### 3.1 From physical model recognition to Image Targets

The first approach used Vuforia Model Targets to recognise plastic planet spheres directly. It was unreliable. A smooth sphere has too few distinctive geometric features, so different planets were confused with one another. Saturn tracked better only because its ring gives it an asymmetric silhouette. Because the root cause was the geometry of smooth spheres, tuning tracking parameters could not solve it.

We redesigned the system around flat printed Image Targets, whose high-contrast graphics give Vuforia abundant corner features and predictable pose estimation. The physical object now serves a clearer role: instead of recognising a toy sphere by shape, each printed card acts as a tangible visual key that anchors a digital planet in 3D space.

### 3.2 From a shared orbital display to card-based exploration

An early composition put all eight planets in orbit around a central Sun on a single target. It looked impressive at first glance, but the labels and learning content became crowded and individual planets were too small to inspect. The Stage 1 design adopted the card-based pattern common in museum AR (such as Kivicube-style cards): one card produces one hero model and one entry point to information, establishing a clean visual hierarchy before Stage 2 reintroduced multi-card comparison across separate physical cards.

### 3.3 Scene-as-state architecture

Stage 1 used thirteen build scenes. `LoginScene`, `MainMenuScene` and `ScanScene` handled navigation and provided the multi-target scan template, while ten per-card scenes each isolated one AR experience: `MercuryScene`, `VenusScene`, `Eearth`, `MarsScene`, `JupiterScene`, `SaturnScene`, `UranusScene`, `NeptuneScene`, `SunScene` and `SolarSystemScene` (keeping the legacy filename `Eearth.unity` so existing build references would not break). A lightweight `SceneNavigator` connected the scenes, and `PlanetSceneBuilder` cloned per-planet scenes reproducibly from `ScanScene`.

![Figure 2. Unity scene organisation, AR hierarchy and the Inguz Media Studio prefab library.](report_assets/fig02.jpg)
*Figure 2. Unity scene organisation, AR hierarchy and the Inguz Media Studio prefab library.*

### 3.4 Runtime recognition and content flow

From camera recognition to UI presentation, each step has a single script owner:

1. Vuforia reports an `ObserverBehaviour.OnTargetStatusChanged` event for an Image Target.
2. `VuforiaTargetController` filters the status and forwards target-found / target-lost notifications.
3. In Stage 1 per-planet scenes, `PlanetScanController` (and `ScanController`) resolves the target identifier through `PlanetData.Find` and activates the matching `ScanPlanetContent`.
4. `ScanPlanetContent` instantiates the configured prefab inside a centred presentation root, normalises its diameter, strips broken third-party scripts and attaches `SelfRotation`.
5. Stage 1 enables the floating `INFO` button on recognition; tapping it calls `PlanetCardController.ShowPlanet` to populate the 2D knowledge card while `PlanetPreviewRig` renders a live 3D model into a `RenderTexture`.
6. In Stage 2 (`ScanScene`), `ScanController` extends this pipeline into a multi-card dictionary that simultaneously drives `PlanetAnnotations` (world-space profiles), `GravityJumpComparison` (the four-experiment lab) and `ARSceneLighting` (Sun-card lighting).
7. When direct tracking is lost, the anchored model and its associated UI state are hidden cleanly without destroying cached runtime instances.

Splitting responsibilities across small components kept tracking, model lifecycle, domain data and UI presentation out of a single monolithic controller.

---

## 4. Vuforia target database development

### 4.1 Initial database and target quality

The early `SolarCards` device database held nine lowercase targets: `mercury`, `earth`, `mars`, `jupiter`, `saturn`, `uranus`, `neptune`, `sun` and `solarsystem` (Venus was initially omitted). Exported from Vuforia Target Manager into `Assets/StreamingAssets/Vuforia`, the first target evaluation gave uneven results: Earth and the Sun achieved usable feature ratings, whereas several darker or smoother planet cards scored zero to one star (Figure 3).

![Figure 3. Initial Vuforia target list, with incomplete feature ratings for several recognition images.](report_assets/fig03.jpg)
*Figure 3. Initial Vuforia target list, with incomplete feature ratings for several recognition images.*

### 4.2 Revised recognition artwork

We redesigned the card borders, typography and contrast distribution to increase local gradient detail. After re-uploading the revised artwork, Vuforia Target Manager rated every card in the set at five stars (Figure 4). Fixing the source artwork directly proved far more reliable than trying to compensate for weak feature maps through camera or scene workarounds.

![Figure 4. Revised Image Target database with five-star feature ratings across the set.](report_assets/fig04.jpg)
*Figure 4. Revised Image Target database with five-star feature ratings across the set.*

### 4.3 Final database scope and target-name normalisation

As the project expanded to all ten cards, three XML datasets remained in `Assets/StreamingAssets/Vuforia`: `SolarCards.xml` (nine primary targets), `ARSolarsystem.xml` (supplying the formal `venus` target and referenced by standalone `VenusScene` and `MarsScene`), and `VenusCard.xml` (supplying `venus1` at `0.060000 × 0.056250 m` for `VenusTarget_V` in the shared `ScanScene`).

To prevent historical database naming differences—including Chinese target labels from intermediate exports and numeric suffixes such as `venus1` or `earth1`—from leaking into UI or experiment code, `PlanetData.Find` normalises every incoming Vuforia target string to a canonical lowercase ID (Listing 1).

```csharp
// Listing 1 — Target-name normalisation and suffix stripping (Assets/Scripts/Data/PlanetData.cs)
public static Info Find(string id)
{
    if (string.IsNullOrEmpty(id)) return null;
    id = id.Trim();
    switch (id) // Map Chinese target names from intermediate Target Manager exports
    {
        case "水星": id = "mercury"; break;   case "金星": id = "venus"; break;
        case "地球": id = "earth"; break;     case "火星": id = "mars"; break;
        case "木星": id = "jupiter"; break;   case "土星": id = "saturn"; break;
        case "天王星": id = "uranus"; break;  case "海王星": id = "neptune"; break;
        case "太阳": id = "sun"; break;       case "太阳系": id = "solarsystem"; break;
    }
    id = id.ToLower();
    // Strip trailing digits (e.g. "venus1" -> "venus", "earth1" -> "earth")
    id = System.Text.RegularExpressions.Regex.Replace(id, @"\d+$", "");
    return All.Find(p => p.id == id);
}
```
*Listing 1. `PlanetData.Find` decouples Vuforia dataset naming history from application logic.*

---

## 5. AR scene construction and model lifecycle

### 5.1 Standard scene structure

Every AR scene follows a strict hierarchy: one Vuforia `ARCamera` (with `PhysicsRaycaster` for 3D touch events), Image Target root objects at local position `(0, 0, 0)`, identity rotation and unit scale `(1, 1, 1)`, one child content root carrying `ScanPlanetContent` per target, one HUD `Canvas` and one `EventSystem`. Keeping Image Target transforms unscaled ensures Vuforia's tracking space stays in true metres rather than distorting child offsets.

### 5.2 Model instantiation, union normalisation and rotation

Model prefabs are assigned to `ScanPlanetContent` as asset references rather than placed manually in scenes. On first recognition, `EnsureInstance()` creates a centred `"Presentation"` wrapper, instantiates the prefab, normalises its physical size to `modelDiameter`, tilts the equatorial plane towards the viewer (`modelTilt = 60°`), removes the asset pack's broken `RotateArround` script and attaches `SelfRotation` and `PlanetPinchScale` (Listing 2).

In early Stage 1 prototypes, measuring only the first child `Renderer` failed on multi-part hierarchies: in the full Saturn prefab, a ring child carried local scale `50`, distorting single-renderer normalisation so Stage 1 temporarily fell back to `SaturnAlone`. Refactoring `EnsureInstance()` to compute the union maximum dimension across *all* child `Renderer`s (`localBounds.size × lossyScale`)—combined with `CacheStableGeometry()`, which recentres off-origin meshes onto the primary spherical body—allowed Stage 2's `ScanScene` to restore `SaturnWithRings.prefab` cleanly.

```csharp
// Listing 2 — Runtime prefab normalisation and sanitisation (Assets/Scripts/AR/ScanPlanetContent.cs)
private void EnsureInstance()
{
    if (instance != null || planetPrefab == null) return;
    // Centered wrapper isolates off-center imported pivots during spin and pinch gestures
    instance = new GameObject(planetPrefab.name + " Presentation");
    instance.transform.SetParent(transform, false);
    var visual = Instantiate(planetPrefab, instance.transform);
    visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

    // Measure union max dimension across all child Renderers (handles rings and multi-mesh prefabs)
    var renderers = instance.GetComponentsInChildren<Renderer>(true);
    float maxDim = 0f;
    foreach (var r in renderers)
    {
        if (r == null) continue;
        var s = Vector3.Scale(r.localBounds.size, new Vector3(
            Mathf.Abs(r.transform.lossyScale.x),
            Mathf.Abs(r.transform.lossyScale.y),
            Mathf.Abs(r.transform.lossyScale.z)));
        maxDim = Mathf.Max(maxDim, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
    }
    if (maxDim > 0.0001f)
        instance.transform.localScale *= (modelDiameter / maxDim);

    CacheStableGeometry(visual.transform, renderers); // Recenter sphere & cache invariant radii
    instance.transform.localRotation = Quaternion.Euler(-modelTilt, 0f, 0f);
    if (instance.GetComponent<PlanetPinchScale>() == null)
        instance.AddComponent<PlanetPinchScale>();

    // Strip third-party RotateArround (unassigned pivot causes per-frame NullReferenceException)
    foreach (var mb in instance.GetComponentsInChildren<MonoBehaviour>(true))
        if (mb != null && mb.GetType().Name == "RotateArround") Destroy(mb);

    var spin = instance.GetComponent<SelfRotation>() ?? instance.AddComponent<SelfRotation>();
    spin.degreesPerSecond = rotationSpeed;
}
```
*Listing 2. `ScanPlanetContent.EnsureInstance` normalises multi-renderer bounds, stabilises pivots and replaces faulty third-party rotation scripts at spawn.*

### 5.3 Independent preview rendering

A large planet visible in the Editor's Scene view can easily mislead debugging if it belongs to the UI preview rig rather than the AR target. `PlanetPreviewRig` spawns a separate model near `y = -1000` with `modelDiameter = 1.6f` for its dedicated camera. Recognising that this preview pipeline is completely independent of `ScanPlanetContent` resolved an early diagnostic trap where the knowledge-card preview looked healthy while the AR model on the card was still microscopic.

### 5.4 Project organisation

Figure 5 shows the project scene assets in `Assets/Scenes/App` alongside the `SunScene` hierarchy during Stage 1 verification.

![Figure 5. Project scene assets and the SunScene hierarchy during development.](report_assets/fig05.jpg)
*Figure 5. Project scene assets and the SunScene hierarchy during development.*

---

## 6. Physical-scale calibration

### 6.1 Scaling principle

For a database-driven Vuforia Image Target, the apparent size of the 3D model relative to the physical card depends on one dimensionless ratio:

$$\text{visual proportion} = \frac{\text{modelDiameter}}{\text{ImageTargetBehaviour.mWidth}}$$

The initial uncalibrated scenes paired a `3.0 m` target width (exported by default before physical card dimensions were finalised, still visible on legacy entries in `VenusCard.xml`) with a `0.14 m` model. That yielded `0.14 ÷ 3.0 ≈ 4.7%` coverage, causing the planet to render as a tiny speck at the card centre. Counter-intuitively, enlarging `mWidth` made the model appear even smaller because Vuforia interpreted the 6 cm physical card as a 3 m floor marker far from the camera. Standardising on the real printed card width of `0.06 m` (`60 mm`) established predictable metre-scale sizing: `0.03 m` (`50%` card width) in the Stage 1 per-planet scenes, and `0.05 m` (`83%` card width, leaving ~1 cm clearance between adjacent cards) in Stage 2's multi-card `ScanScene`.

### 6.2 Database XML as the size authority

Editing `ImageTargetBehaviour` width in the Unity Inspector alone had no runtime effect because Vuforia reloads authoritative target dimensions from the dataset `.xml` file during initialisation, and Inspector validation recalculates height if `mAspectRatio` is stale. Both the XML `size` attributes and the serialized `ImageTargetBehaviour` properties had to be synchronised together. We automated this across all scenes with `SolarSystemTargetRepair` and `ScanSceneARBuilder` (Listing 3).

```csharp
// Listing 3 — Synchronising serialized ImageTarget fields with Vuforia XML (SolarSystemTargetRepair.cs)
Undo.RecordObject(target.transform, "Bind Vuforia Image Target");
target.transform.localScale = Vector3.one; // Keep tracking space in true metres
name.stringValue = targetName;
path.stringValue = databasePath;
type.intValue = 0;                         // From Database (0)
data.FindProperty("mWidth").floatValue = size.width;
data.FindProperty("mHeight").floatValue = size.height;
data.FindProperty("mAspectRatio").floatValue = size.height / size.width;
data.ApplyModifiedProperties();
```
*Listing 3. Editor repair automation enforces unit transform scale and exact XML width/height parity across AR scenes.*

### 6.3 Final ten-scene configuration (Stage 1 baseline)

| AR scene | Database / target | Target width × height (m) | Model diameter (m) | Verified ratio |
| --- | --- | --- | --- | --- |
| `MercuryScene` | `SolarCards / mercury` | `0.060000 × 0.062426` | `0.030` | `50%` |
| `VenusScene` | `ARSolarsystem / venus` | `0.060000 × 0.064459` | `0.030` | `50%` |
| `Eearth` | `SolarCards / earth` | `0.060000 × 0.080168` | `0.030` | `50%` |
| `MarsScene` | `ARSolarsystem / mars` | `0.060000 × 0.060423` | `0.030` | `50%` |
| `JupiterScene` | `SolarCards / jupiter` | `0.060000 × 0.066882` | `0.030` | `50%` |
| `SaturnScene` | `SolarCards / saturn` | `0.060000 × 0.064678` | `0.030` | `50%` |
| `UranusScene` | `SolarCards / uranus` | `0.060000 × 0.065492` | `0.030` | `50%` |
| `NeptuneScene` | `SolarCards / neptune` | `0.060000 × 0.065342` | `0.030` | `50%` |
| `SunScene` | `SolarCards / sun` | `0.060000 × 0.066228` | `0.030` | `50%` |
| `SolarSystemScene` | `SolarCards / solarsystem` | `0.060000 × 0.065524` | `0.030` | `50%` |

`ScanPlanetContent` keeps `0.03f` (`CardW × 0.5f`) as its default serialized `modelDiameter`, while `ScanSceneARBuilder` explicitly assigns `CardW = 0.06f`, `PlanetDia = 0.05f` for individual bodies and `0.13f` for the composite `SolarSystem.prefab` when generating the Stage 2 shared scene.

### 6.4 Interpretation of the measurement

The `50%` Stage 1 ratio compares the largest union `Renderer` bounding-box dimension against the physical `60 mm` target width. For ringed or multi-body prefabs (`SaturnWithRings`, `SolarSystem`), the outer rings or orbital span govern `maxDim`, so `ScanPlanetContent` separately caches `localBodyRadius` (the primary spherical body) and `localVisualRadius` (the full visual envelope) for downstream UI and jumper placement.

---

## 7. User interface and educational content

### 7.1 Navigation and scanning interface

In Stage 1, login and registration acted as a local demonstration flow before entering `MainMenuScene` and the scan HUD (`PLEASE SCAN THE PLANET`). A floating `INFO` button (`BrowseButton`) remained hidden until Vuforia confirmed recognition, preventing users from opening empty or mismatched panels, and closing the card returned to AR without destroying the tracked model.

### 7.2 Knowledge card

The Stage 1 knowledge card (`PlanetCardController`) presents a title, tagline, four thematic sections (*What is it?*, *How Special?*, *Life* and *Fun Fact*) and up to six `KEY FACTS` rows (`ORDER`, `DIAMETER`, `DISTANCE`, `ORBIT`, `ROTATION`, `MOONS`) supplied by `PlanetStats` and `PlanetData`. Rows whose values do not apply—such as orbital period or moon count on the Sun—are automatically collapsed (`SetActive(false)`). When pre-rendered card artwork exists in `Resources/Cards/<Display>Card`, `UpdateCardArt` adapts the panel aspect ratio dynamically. During testing, unbound Inspector elements in `tabButtons` caused a startup `NullReferenceException`; we added an explicit index-reporting null guard in `Awake()` to pinpoint broken scene bindings immediately.

### 7.3 Live 3D preview

When rendering dynamic 3D previews inside the Stage 1 panel, `PlanetPreviewRig` allocates an anti-aliased `1024 × 1024` `RenderTexture` fed by a dedicated camera culling only Layer 8 (`PlanetPreview`), keeping the UI preview isolated from main-camera lighting and AR tracking (Listing 4).

```csharp
// Listing 4 — Off-screen Layer-8 RenderTexture preview rig (Assets/Scripts/AR/PlanetPreviewRig.cs)
private void Awake()
{
    rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
    rt.Create();
    if (previewCamera != null) previewCamera.targetTexture = rt;
}

public void Show(string planetId)
{
    if (instance != null) Destroy(instance);
    var prefab = LoadPrefab(planetId);
    if (prefab == null) return;

    instance = Instantiate(prefab, spawnPoint);
    instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    SetLayerRecursively(instance, spawnPoint.gameObject.layer); // Isolate on Layer 8 (PlanetPreview)
}
```
*Listing 4. `PlanetPreviewRig` isolates the rotating UI preview on Layer 8 via an off-screen `RenderTexture`.*

### 7.4 Reproducible interface generation

Custom Editor tools under `Solar System > Setup` and `Solar System > Repair` (`ScanSceneARBuilder`, `PlanetSceneBuilder`, `SolarSystemTargetRepair`, `Step6ApkBuilder`) generate and repair recurring hierarchies from code. Automating scene construction ensured consistent `60 mm` target settings and taught a critical lesson about safe Editor scripting: always destroy the specific component's `GameObject` rather than calling `transform.root.gameObject`, which once wiped out an `ARCamera` hierarchy during early iteration.

---

## 8. Technical challenges and resolutions

The table below summarises the most costly engineering issues encountered in Stage 1, their root causes and the permanent fixes retained in the codebase.

| Challenge | Diagnosed cause | Resolution |
| --- | --- | --- |
| `UnassignedReferenceException` on every frame | Asset pack's `RotateArround` script had an unassigned `pivotObject` (logged >44,000 errors in one run). | Stripped `RotateArround` by type name at spawn (`Listing 2`) and replaced it with `SelfRotation`. |
| Duplicate Trackables warning | A legacy `EarthTarget` shell coexisted beside `EarthTarget_V`. | Located stale objects via scene/prefab audit and added automated orphan cleanup in `ScanSceneARBuilder`. |
| Model appeared as a tiny dot | A `0.14 m` model on an uncalibrated `3.0 m` target gave `4.7%` card coverage. | Calibrated target width to `0.06 m` (`60 mm` card) with `0.03 m` (Stage 1) and `0.05 m` (Stage 2) diameters. |
| Inspector size edits had no runtime effect | Vuforia reloads authoritative dimensions from dataset `.xml` files at startup. | Updated `.xml` files and serialized `ImageTargetBehaviour` properties together (`Listing 3`). |
| Target height changed unexpectedly | Vuforia recalculated `mHeight` from a stale `mAspectRatio`. | Computed aspect ratio explicitly alongside `mWidth` and `mHeight` during serialized binding. |
| Target tracked but no model appeared | Content child or `ScanPlanetContent` prefab reference was missing in `JupiterScene`. | Restored content hierarchy and added `CheckPrefabAssigned` verification to the scene builder. |
| Silent recognition failure on Solar System card | `SolarSystemTarget_V` was inactive while an unbound `ImageTarget` competed with it. | Built `SolarSystemTargetRepair` to reactivate the valid target, enforce unit scale and disable stray targets. |
| Scene view showed a large model but Play Mode did not | Hand-dragged prefabs or `PlanetPreviewRig` (`y = -1000`) were mistaken for runtime AR instances. | Removed hand-placed duplicates and relied strictly on runtime bounds probes. |
| Broken scene references after file sync | Windows `robocopy /MIR` deleted `.meta` files and broke asset GUIDs. | Switched to non-destructive sync and tracked `.meta` files + Git LFS properly. |
| JSON parse failure after scripted config edits | PowerShell wrote UTF-8 with BOM into Unity config files. | Standardised Editor file writers on `new UTF8Encoding(false)` (UTF-8 without BOM). |
| `ARCamera` hierarchy vanished during generation | Cleanup code called `DestroyImmediate(transform.root.gameObject)`. | Scoped destruction strictly to verified target/content `GameObject` instances. |
| Locked `bee_backend` / unresponsive automation | Running builds or scripts while Unity remained in Play Mode blocked compilation. | Exited Play Mode and waited for idle compiler state before running Editor build pipelines. |

*(Note: `NoSubscription` console messages from `com.unity.ai.assistant` are harmless Editor package noise unrelated to Vuforia runtime tracking.)*

---

## 9. Verification and results

### 9.1 Verification method

Stage 1 runtime verification combined static scene/XML audits (`ScanSceneARProbe`, `SolarSystemTargetRepair`) with Play Mode probes in the Unity Editor. Static checks validated active states, component presence, dataset paths, XML dimension parity, unit transform scales and Build Settings membership. Runtime probes entered Play Mode, invoked `VuforiaTargetController.SimulateFound()` and `SimulateLost()`, measured live `Renderer` world bounds, checked centering offsets and exercised `INFO` panel transitions. Crucially, verification scripts had to resolve the exact `.xml` dataset referenced by each scene's `mDataSetPath` rather than merging all XML files globally by target name.

### 9.2 Confirmed editor results

- All ten Stage 1 AR scenes contained an active target, `VuforiaTargetController` bridge and `ScanPlanetContent` with a valid prefab reference.
- Every scene's serialized target dimensions matched its bound dataset XML (`0.060000 m` width).
- Runtime model bounds measured `0.030 m` against `0.060 m` targets (`50%` visual coverage) across the Stage 1 scenes, centred within millimetres of the target origin.
- Simulated tracking loss hid runtime models cleanly, and simulated recognition enabled `INFO` card opening, tab switching and closing without losing AR state.
- All intended scenes compiled cleanly with zero C# errors.

### 9.3 Packaging and unverified hardware behaviour

`Step6ApkBuilder` (`Solar System > Setup > Step6 Build Android APK`) configures `IL2CPP`, `ARM64`, portrait orientation, minimum SDK 29 and `OpenGLES3` (locked ahead of Vulkan for Vuforia 11 stability), producing `ARSolarSystem.apk` (alongside the Stage 2 build `ar-card.apk`). Confirming APK generation verifies the build pipeline, not physical optical performance: camera intrinsics, viewing distance, exhibition lighting glare, card matte finish, thermal throttling and hand-held tracking stability still require on-device verification.

---

## 10. Museum prototype (Stage 2)

AstroScape Stage 2 was redesigned for an unassisted hands-on planet table in an astronomy gallery. A visitor picks up a tablet at the home screen, taps **Start scanning**, explores a first planet card through guided touch gestures, and places a second card beside it to run a comparative science experiment. All visitor-facing prompts, profiles and explanations are presented in English.

### 10.1 Changes from the single-card build

| Aspect | Stage 1 (Single-card build) | Stage 2 (Museum prototype) |
| --- | --- | --- |
| Navigation | Local login, main menu and 10 per-planet scenes (`13` scenes total) | Streamlined 2-scene build (`MainMenuScene` → shared `ScanScene`); **End experience** resets for the next visitor |
| Card tracking | One active target at a time (`30 mm` model on `60 mm` card) | Up to **5 simultaneous targets** (`TRACKED` only); `50 mm` planets and `130 mm` Solar System on `60 mm` cards |
| Touch & UI | Screen-space `INFO` modal with `RenderTexture` preview | **Tap** opens left-side world-space profile; **drag** rotates; **pinch** resizes (`0.5×–3×`); **hold + drag** moves within `10 cm` |
| Learning activity | Passive reading of one celestial body | Two-card **Predict–Observe–Explain** lab across four experiments (*Jump*, *Spin*, *Orbit*, *Size*) |
| Sun card | Displays standalone Sun model | Dynamically illuminates all tracked planets from the Sun card's real-time 3D position |

### 10.2 The four experiments

The comparison lab follows the **Predict–Observe–Explain (POE)** pedagogical framework (White & Gunstone, 1992). When at least two planetary cards are tracked (excluding `sun` and `solarsystem`, which have no solid planetary comparison role), visitors predict a winner or a tie (`=`), trigger a synchronised AR demonstration, and read quantitative results alongside a concise physical explanation. *Jump* is the default experiment.

| Tab | Question | AR demonstration observed by the visitor |
| --- | --- | --- |
| **Jump** | *Where can you jump higher?* | Two camera-facing stick figures launch simultaneously at `3.13 m/s` (`0.45×` playback speed); the weaker-gravity jumper rises higher and stays airborne longer. |
| **Spin** | *Which planet has a shorter day?* | Both planets spin at their true relative sidereal rates (`WinnerTurns = 2` over `4 s`); Venus visibly rotates backwards (retrograde). |
| **Orbit** | *Which planet has a shorter year?* | Both planets glide off their cards (`OrbitRace`) to orbit the tracked Sun card—or a generated stand-in Sun midpoint—with live lap progress bars. |
| **Size** | *Which planet is bigger?* | The larger planet expands (`1.6×`) while the smaller scales to their true NASA diameter ratio over `1.6 s`. |

Planetary surface gravities, sidereal rotation periods, orbital periods and equatorial diameters follow the NASA Planetary Fact Sheet (Williams, n.d.), with explicit UI notes disclosing simplifications (such as non-scale orbit radii and the `1 bar` atmospheric pressure reference level used for gas and ice giants).

### 10.3 System overview

| Component(s) | Architectural role |
| --- | --- |
| `MainMenuPresentation`, `ARScanUIController` | Safe-area home screen layout, step-by-step first-card onboarding, gesture progress and card-loss recovery prompts |
| `VuforiaTargetController`, `ScanController` | Strict `Status.TRACKED` gating, target-to-model dictionary (`trackedContents`), screen wake-lock (`SleepTimeout.NeverSleep`) and subsystem sync |
| `ScanPlanetContent`, `PlanetAnnotations`, `PlanetPanelLayout` | Rotation-invariant geometry centres, floating labels, world-space profiles and obstacle-subtracting 2D rectangle layout |
| `PlanetTapTarget`, `PlanetPinchScale`, `GestureTutorialPreview` | Gesture disambiguation (tap vs. drag vs. hold-move vs. two-finger pinch) and animated onboarding overlays |
| `GravityJumpComparison`, `GravityGuessRound`, `PlanetLab`, `OrbitRace`, `GravityStickFigure` | Responsive bottom lab dock, pure-C# POE round state machine, NASA constants, orbital race renderer and procedural SDF stick-figure sprites |
| `ARSceneLighting`, `SunLampMath` | Camera-aligned key light, inverse-square compensated per-planet Sun point lights, URP light-layer isolation and baked night-mask override |

### 10.4 Problems solved during Stage 2 prototyping

| Observed issue | Root cause & engineering resolution |
| --- | --- |
| Ghost planets remained on screen after removing a physical card | Vuforia `EXTENDED_TRACKED` retained dead-reckoned poses out of frame. Restricted visibility strictly to `Status.TRACKED` (`Listing 5`). |
| Bottom lab clipped notches or hid AR action on different aspect ratios | Anchored the lab dock to `Screen.safeArea`, placing the primary action beside choices on wide tablets and below choices on narrow portrait phones, while registering `ScreenExclusions` for spatial labels. |
| Floating names and profiles wobbled as planets spun or overlapped jumpers | Replaced raw mesh bounds with `CacheStableGeometry` spherical envelopes and built `PlanetPanelLayout` (`Listing 8`) with obstacle subtraction and side-switching hysteresis. |
| Multi-part stick-figure limbs flickered where sprites overlapped in depth | Replaced separate limb renderers with `GravityStickFigure.Artwork`, rasterising anti-aliased core + outline signed-distance segments into one precomposited `144 × 224` sprite per pose. |
| Moving the Sun card dimmed distant planets, lit adjacent cards' dark sides, or fought baked shader shadows | Compensated intensity by `distance²`, isolated each planet's lamp on its own URP `RenderingLayerMask` bit (`1..7`), and overrode the shader's baked night mask via `MaterialPropertyBlock` (`Listing 7`). |

### 10.5 Multi-card tracking

Build Settings in Stage 2 enable exactly two scenes: `MainMenuScene` (index 0) and `ScanScene` (index 1). `ScanScene` holds ten configured Image Targets (`EarthTarget_V` through `SolarSystemTarget_V`) with Vuforia configured for up to five simultaneous targets.

To prevent removed cards from lingering via SLAM / extended tracking, `VuforiaTargetController` maps only `Vuforia.Status.TRACKED` to an active target name and treats `EXTENDED_TRACKED` or `LIMITED` as tracking loss. `ScanController` normalises incoming target names via `PlanetData.Find`, stores active instances in `trackedContents` keyed by canonical planet ID, keeps the museum screen awake (`SleepTimeout.NeverSleep`), and synchronises annotations, the comparison lab and Sun lighting on every state transition (Listing 5).

```csharp
// Listing 5 — Direct-tracking gate and multi-card registry (VuforiaTargetController.cs & ScanController.cs)
// In VuforiaTargetController: reject EXTENDED_TRACKED poses once a physical card leaves camera view
private void OnStatusChanged(Vuforia.ObserverBehaviour behaviour, Vuforia.TargetStatus status)
{
    SetTrackedTarget(status.Status == Vuforia.Status.TRACKED ? behaviour.TargetName : null);
}

// In ScanController: bind each canonical planet ID to its own target content and sync subsystems
public void OnTrackingFound(string targetName, ScanPlanetContent content)
{
    var info = PlanetData.Find(targetName);
    if (info == null || content == null) return;
    if (trackedContents.TryGetValue(info.id, out var previous))
    {
        if (previous == content) return;
        HideContent(previous);
    }
    trackedContents[info.id] = content;
    content.Show();
    if (content.Model != null) annotations.Track(content, info);
    gravityLab.Sync(trackedContents);
    SyncSunlight();
}
```
*Listing 5. Filtering strictly on `Status.TRACKED` and keying `trackedContents` by canonical ID eliminates ghost models and synchronises multi-card state.*

When three or more eligible planets are visible simultaneously, `<` and `>` cycle buttons next to the lab prompt step through available pairs without restarting tracking. Losing an unselected card preserves an active round; losing either compared card resets the round cleanly and promotes a remaining tracked planet or prompts the visitor to re-scan.

### 10.6 Planet lab and round state

The POE flow is modelled as a pure C# state machine in `GravityGuessRound` (`Guessing → Ready → Jumping → Result`), completely decoupled from `MonoBehaviour` so every state transition and edge case can be verified in fast EditMode tests (Listing 6). Selecting a prediction (`First`, `Same`, `Second`) transitions to `Ready` and unlocks the start button; `Begin()` enters `Jumping` and locks all prediction, pair-cycling and experiment tabs while an accumulated `runClock` (clamped to `MaxFrameStep = 0.1 s` per frame so background pauses never skip the animation) drives the demonstration. `Answer` remains `None` until `Finish()` is called when the animation completes.

In *Jump*, `PlanetGravity` models vertical motion under constant surface gravity $g$ with launch speed $v_0 = 3.130495\text{ m/s}$ (chosen so Earth's $g = 9.8\text{ m/s}^2$ yields an intuitive $0.50\text{ m}$ jump, compared with $1.32\text{ m}$ on Mars and Mercury where $g = 3.7\text{ m/s}^2$, or $0.21\text{ m}$ on Jupiter at $g = 23.1\text{ m/s}^2$). `PlanetLab.Answer` unifies winner evaluation across all four tabs: only `Size` rewards the larger number, whereas `Jump` (weaker $g$), `Day` (shorter rotation period) and `Year` (shorter orbital period) reward the smaller physical value.

```csharp
// Listing 6 — POE state machine, jump kinematics and winner rule (GravityGuessRound.cs, PlanetGravity.cs, PlanetLab.cs)
public sealed class GravityGuessRound
{
    public GravityGuessPhase Phase { get; private set; } // Guessing -> Ready -> Jumping -> Result
    public GravityGuess Prediction { get; private set; }
    public GravityGuess Answer { get; private set; }
    public bool IsCorrect => Phase == GravityGuessPhase.Result && Prediction == Answer;

    public bool Choose(GravityGuess guess)
    {
        if ((Phase != GravityGuessPhase.Guessing && Phase != GravityGuessPhase.Ready) ||
            guess == GravityGuess.None) return false;
        Prediction = guess;
        Phase = GravityGuessPhase.Ready;
        return true;
    }
    public bool Begin() => Phase == GravityGuessPhase.Ready && (Phase = GravityGuessPhase.Jumping) == GravityGuessPhase.Jumping;
    public void Finish(GravityGuess answer)
    {
        if (Phase != GravityGuessPhase.Jumping || answer == GravityGuess.None) return;
        Answer = answer;
        Phase = GravityGuessPhase.Result;
    }
}

public static class PlanetGravity // LaunchSpeed = 3.130495 m/s -> 0.50 m peak on Earth (g = 9.8 m/s²)
{
    public const float LaunchSpeed = 3.130495f;
    public static float Peak(float g) => LaunchSpeed * LaunchSpeed / (2f * g);
    public static float FlightTime(float g) => 2f * LaunchSpeed / g;
    public static float Height(float g, float t) => t < 0 ? 0 : Mathf.Max(0, LaunchSpeed * t - 0.5f * g * t * t);
}

// In PlanetLab: Size rewards the larger diameter; Jump (g), Day (hours) and Year (days) reward the smaller value
public static GravityGuess Answer(LabExperiment exp, float first, float second) =>
    Mathf.Approximately(first, second) ? GravityGuess.Same :
    ((exp == LabExperiment.Size ? first > second : first < second) ? GravityGuess.First : GravityGuess.Second);
```
*Listing 6. Separating `GravityGuessRound`, `PlanetGravity` and `PlanetLab` from UI code keeps the POE rules deterministic and unit-testable.*

### 10.7 Sun-card lighting

When the Sun card and at least one planet card are tracked together, `ARSceneLighting` cross-fades (`blendSeconds = 0.4 s`) from its default camera-aligned directional key light (`1.35` intensity, flat `0.8` ambient) to dark space ambient (`nightAmbientColor = (0.07, 0.075, 0.10)`) and spawns a dedicated point light per visible planet.

Three subtle rendering problems had to be solved together (Listing 7):
1. **Constant irradiance across card distances:** `SunLampMath.TryCompute` places each planet's point light along the vector towards the Sun card at $d = \min(6R, \|\mathbf{p}_{\text{sun}} - \mathbf{p}_{\text{planet}}\|)$ (placing the terminator near $80^\circ$ while never overshooting the Sun if cards touch), and sets `intensity = brightness * d * d` to cancel URP's $1/d^2$ point-light attenuation. Moving the Sun card across the table rotates the lit hemisphere without dimming or blowing out the planet.
2. **Zero cross-planet light bleed:** Two cards placed side by side would normally illuminate each other's dark hemispheres. `ClaimRenderers` assigns each planet and its dedicated lamp a unique URP `RenderingLayerMask` bit (`1u << layer`, bits `1..7`, leaving bit `0` for the shared key light—ample for up to five simultaneous cards).
3. **Baked night-mask override:** The asset pack's `PlanetRotationAndMask` Shader Graph multiplies a static night-side mask texture (`Texture2D_BF5AEFF2`) into albedo. `ClaimRenderers` applies a per-renderer `MaterialPropertyBlock` substituting `Texture2D.whiteTexture` while Sun lighting is active, and clears it (`SetPropertyBlock(null)`) when the Sun card leaves view.

```csharp
// Listing 7 — Distance-invariant Sun lamp & URP light-layer isolation (SunLampMath.cs & ARSceneLighting.cs)
public static bool TryCompute(Vector3 source, Vector3 planet, float radius, float brightness, out Pose pose)
{
    pose = default;
    var toSource = source - planet;
    if (radius <= 0f || toSource.sqrMagnitude <= radius * radius * 0.01f) return false;
    // Place lamp 6 radii toward the Sun, clamped so it never passes behind a nearby Sun card
    float distance = Mathf.Min(radius * 6f, toSource.magnitude);
    pose.position = planet + toSource.normalized * distance;
    pose.range = distance + radius * 3f;
    pose.intensity = brightness * distance * distance; // Cancel 1/d² falloff -> constant surface irradiance
    return true;
}

private void ClaimRenderers(ScanPlanetContent content, Light lamp, bool hideBakedNight)
{
    int layer = 0; // Reserve bit 0 for shared key light; allocate bits 1..7 per tracked planet
    for (int candidate = 1; candidate < 8 && layer == 0; candidate++)
        if (!layers.ContainsValue(candidate)) layer = candidate;

    lamp.GetUniversalAdditionalLightData().renderingLayers = (RenderingLayerMask)(1u << layer);
    if (layer != 0) layers[content] = layer;
    block ??= new MaterialPropertyBlock();
    foreach (var r in content.Model.GetComponentsInChildren<Renderer>(true))
    {
        r.renderingLayerMask |= 1u << layer;
        if (hideBakedNight && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BakedNightTexture))
        {
            r.GetPropertyBlock(block);
            block.SetTexture(BakedNightTexture, Texture2D.whiteTexture); // Suppress static baked night mask
            r.SetPropertyBlock(block);
        }
    }
}
```
*Listing 7. `SunLampMath` and `ARSceneLighting` combine $d^2$ intensity compensation, URP rendering layers and `MaterialPropertyBlock` overrides.*

### 10.8 Touch gestures and profile panels

After the first card is recognised, `ARScanUIController` and `GestureTutorialPreview` guide two animated interactions: a two-finger pinch (`>= 6%` scale change required) followed by a press-and-hold drag (`moveHoldSeconds = 0.5 s`, `>= 3 mm` world displacement within a `10 cm` anchor radius). Visitors can skip the tutorial or place a second planet card at any moment to jump straight into the lab; if the first card temporarily leaves view, onboarding pauses and resumes at the same step upon reacquisition.

Gesture target selection and world-space UI placement avoid physics-collider pitfalls and AR tracking jitter (Listing 8):
- `PlanetPinchScale.PlanetAtPosition` casts a ray through the two-finger midpoint against every visible `Renderer.bounds` (skipping `GraphicRaycaster` UI hits and particle systems), locking `gestureOwner` to the frontmost hit planet—including thin geometries such as Saturn's rings—without requiring mesh colliders.
- `PlanetTapTarget` locks interaction mode at `OnBeginDrag`: drags begun before `0.5 s` rotate the planet around camera axes while pausing `SelfRotation`, whereas drags after a `0.5 s` hold translate the planet across a camera-parallel plane clamped to `moveRadius = 0.1 m`.
- Tapping opens a scrollable world-space profile (`PlanetAnnotations`) positioned to the planet's left via `PlanetPanelLayout`. `PlanetPanelLayout` subtracts expanded obstacle rectangles (all visible planets, open panels, jump trajectories, orbital discs and the bottom lab) from the safe area, scores candidate rectangles by proximity and readable area, applies an `80 px` `SwitchPenalty` hysteresis so camera micro-jitter does not flip labels up and down, and smooths motion via an adaptive exponential damper (`Follow`).

```csharp
// Listing 8 — Midpoint renderer raycast & hysteresis-stabilised layout (PlanetPinchScale.cs & PlanetPanelLayout.cs)
// Collider-free midpoint selection in PlanetPinchScale (supports Saturn rings without MeshColliders)
var ray = camera.ScreenPointToRay(midpoint);
foreach (var planet in visiblePlanets)
    foreach (var r in planet.modelRenderers)
    {
        if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
        if (!r.bounds.IntersectRay(ray, out float dist) || dist >= closest) continue;
        float depth = camera.WorldToViewportPoint(ray.GetPoint(dist)).z;
        if (depth >= camera.nearClipPlane && depth <= camera.farClipPlane) { closest = dist; nearest = planet; }
    }

// Candidate free-space scoring with side-switch hysteresis in PlanetPanelLayout.FindSpace
var candidate = new Rect(
    Mathf.Clamp(target.center.x - width * 0.5f, space.xMin, space.xMax - width),
    Mathf.Clamp(target.center.y - height * 0.5f, space.yMin, space.yMax - height), width, height);
float score = Vector2.Distance(candidate.center, target.center)
    + (1f - width * height / (preferred.x * preferred.y)) * 240f;
if (previousOffset.HasValue) // Penalise side-flipping under small AR pose jitter (SwitchPenalty = 80 px)
    score += Mathf.Min(SwitchPenalty, Vector2.Distance(candidate.center - target.center, previousOffset.Value));
```
*Listing 8. Renderer-bounds raycasting and hysteresis-weighted rectangle packing keep touch gestures and floating UI stable.*

### 10.9 Automated tests

Because domain logic (`PlanetData`, `PlanetGravity`, `PlanetLab`, `GravityGuessRound`, `PlanetPanelLayout`, `SunLampMath`) is isolated from Vuforia hardware callbacks, the `SolarSystemAR.Tests` EditMode assembly tests it deterministically in milliseconds. Running Unity Test Framework against commit `159da6d` produced **61 passed, 0 failed, 0 skipped** across seven test fixtures (`GravityGuessRoundTests`, `PlanetDataTests`, `PlanetGravityTests`, `PlanetLabTests`, `PlanetPanelLayoutTests`, `PlanetPinchSelectionTests` and `SunLampMathTests`). Listing 9 shows two representative tests verifying POE answer gating and distance/size-invariant Sun-lamp irradiance.

```csharp
// Listing 9 — Deterministic EditMode verification excerpts (GravityGuessRoundTests.cs & SunLampMathTests.cs)
[Test]
public void ResultStaysHiddenUntilBothLand()
{
    round.Choose(GravityGuess.Second);
    round.Begin();
    Assert.AreEqual(GravityGuess.None, round.Answer); // Answer remains hidden during Jumping phase
    Assert.IsFalse(round.IsCorrect);
    round.Finish(Earth, Mars);                        // 9.8 m/s² vs 3.7 m/s² -> Mars (Second) wins
    Assert.AreEqual(GravityGuessPhase.Result, round.Phase);
    Assert.AreEqual(GravityGuess.Second, round.Answer);
    Assert.IsTrue(round.IsCorrect);
}

[Test]
public void BrightnessOnThePlanetDoesNotDependOnCardDistanceOrPlanetSize()
{
    SunLampMath.TryCompute(new Vector3(0.1f, 0f, 0f), Vector3.zero, 0.015f, 1.6f, out var near);
    SunLampMath.TryCompute(new Vector3(0.9f, 0f, 0f), Vector3.zero, 0.015f, 1.6f, out var far);
    SunLampMath.TryCompute(new Vector3(0.9f, 0f, 0f), Vector3.zero, 0.05f,  1.6f, out var big);
    Assert.AreEqual(near.intensity, far.intensity, 1e-6f);
    Assert.AreEqual(1.6f, near.intensity / Mathf.Pow(0.015f * SunLampMath.DistanceInRadii, 2f), 1e-4f);
    Assert.AreEqual(1.6f, big.intensity  / Mathf.Pow(0.05f  * SunLampMath.DistanceInRadii, 2f), 1e-4f);
}
```
*Listing 9. Representative NUnit EditMode assertions from the 61-test suite (`SolarSystemAR.Tests`).*

Separate Unity Play Mode checks used `VuforiaTargetController` context-menu simulations and simulated touch input to exercise the full museum loop: home screen → first-card onboarding → pinch and hold-drag completion → world-space profile inspection → two-card prediction → jump/spin/orbit/size demonstrations → card-loss recovery → return to home.

### 10.10 Screenshots of the current build

Figures 6 to 11 in Appendix D document the Stage 2 prototype from the home screen through the final experiment explanation. They were captured in Unity Play Mode (`900 × 1200` tablet aspect ratio) with simulated card tracking and the camera background disabled. Physical-device recognition and museum visitor testing remain pending verification.

---

## 11. Limitations and future work

### 11.1 Physical device testing

Test the submitted build (`ar-card.apk` / `ARSolarSystem.apk`) with final matte-stock `60 mm` cards on the intended museum Android tablet. Record device model, Android version and build revision. Measure recognition distance, time to first recognition and reacquisition latency while moving cards under dim, direct and glare-producing gallery lighting, including card swaps mid-experiment.

> **Pending verification.** Physical optical recognition, viewing distance, multi-card tracking tolerance, frame rate, thermal behaviour and tablet ergonomics have yet to be established on target hardware.

### 11.2 Saturn ring validation

`ScanScene` now binds `SaturnTarget_V` to `Assets/Prefabs/SaturnWithRings.prefab` normalised via union renderer bounds (`Listing 2`). Verify ring silhouette clarity, Sun-card lighting response and midpoint pinch/tap selection on the printed Saturn card on physical hardware.

> **Pending verification.** Record any ring alpha clipping, lighting artefacts or touch-selection edge cases on the physical device.

### 11.3 Remaining scene clean-up

The ten Stage 1 per-planet scenes remain in `Assets/Scenes/App` as historical development assets but are excluded from Stage 2 `EditorBuildSettings` (which ships only `MainMenuScene` and `ScanScene`). Before final deployment, confirm no duplicate hand-placed models exist in enabled scenes while preserving serialized target and UI bindings.

### 11.4 Educational and interaction extensions

Future iterations could evaluate bilingual museum copy (English / Bahasa Melayu / Chinese), audio narration and font-scale accessibility options, once baseline visitor observation confirms whether guests complete the two-gesture onboarding and grasp the POE explanation without staff prompting.

### 11.5 Visitor testing & protocol

The project evaluation plan pairs an early Wizard-of-Oz paper test (a facilitator moving paper jumpers to test whether prediction sparks curiosity) with an unassisted tablet trial at a mock exhibit table.

**Visitor test protocol:** Give each participant or group the tablet with the Earth and Mars cards set out on the table. Observe before intervening and log any staff assistance against five questions:
1. Can the visitor scan the first card and interpret the recognition feedback?
2. Can the visitor reproduce the two-finger pinch and one-finger hold-and-drag gestures from the animated prompts?
3. Does the visitor notice the prompt to place a second card while keeping both cards in camera view?
4. Can the visitor select a prediction, trigger the jump and explain why the two heights differ in their own words?
5. Can the visitor tap **End experience** to return the tablet to its home state for the next guest?

> **Pending verification.** Record participant count, setting, time on task, intervention points and resulting UI adjustments. This report documents the implemented prototype and test protocol prior to gallery trials.

---

## 12. Conclusion

AstroScape began as a single-card AR recognition study. Replacing Model Targets on featureless plastic spheres with five-star printed Image Targets provided reliable visual features, while synchronising Vuforia XML datasets with multi-renderer runtime normalisation (`ScanPlanetContent`) solved persistent scale mismatches.

Stage 2 evolved that technical foundation into a cohesive museum learning experience inside one shared scanning scene. Visitors practise touch manipulation through live feedback, inspect world-space profiles that automatically avoid occluding planets, illuminate day–night hemispheres with a physical Sun card (`SunLampMath` + URP light layers), and compare planetary physics through a four-experiment Predict–Observe–Explain lab (`GravityGuessRound`, `PlanetLab`).

Automated EditMode verification (`61/61` passing tests at commit `159da6d`) and simulated Play Mode walkthroughs confirm the integrity of the software architecture. The essential next step is physical validation with printed `60 mm` cards on exhibition tablets and observational testing with real museum visitors.

---

## References and asset attribution

- Inguz Media Studio. (n.d.). *The Amazing Solar System* [3D asset pack]. Unity Asset Store. Source of planetary meshes, base textures and card illustrations.
- PTC. (n.d.). *Vuforia Engine developer library*. https://developer.vuforia.com/library/
- Unity Technologies. (n.d.). *Unity 6 user manual*. https://docs.unity3d.com/
- White, R., & Gunstone, R. (1992). *Probing understanding*. Falmer Press.
- Williams, D. R. (n.d.). *Planetary fact sheet*. NASA Space Science Data Coordinated Archive. https://nssdc.gsfc.nasa.gov/planetary/factsheet/
- **Interaction inspiration:** Kivicube-style card-based AR exhibits, extended to multi-card tabletop inquiry.
- **Project repository:** https://github.com/zed1902209846-dotcom/Experiential-Design
- **Demo video:** https://youtu.be/Hhd0_aE8rqk
- **Codebase baseline:** Stage 2 implementation verified at commit `159da6d`.

---

## Appendix A. Implementation components (Stage 1)

| Component or asset | Responsibility |
| --- | --- |
| `ScanPlanetContent` | Runtime prefab instantiation, multi-renderer diameter normalisation, pivot centring, `RotateArround` removal and `SelfRotation` (`Listing 2`) |
| `PlanetScanController` / `ScanController` | Tracking-state response, target-name resolution, `INFO`-button activation and Stage 1 browser opening |
| `VuforiaTargetController` | Bridge between Vuforia `ObserverBehaviour` status and application tracking events, plus Editor context-menu simulation |
| `PlanetData` / `PlanetStats` | Structured English educational copy, six-row key facts and bilingual/numeric target-name normalisation (`Listing 1`) |
| `PlanetCardController` | Stage 1 2D knowledge-card population, defensive `tabButtons` binding, blank-stat hiding and close behaviour |
| `PlanetPreviewRig` | Layer-8 isolated `1024 × 1024` `RenderTexture` live 3D preview (`Listing 4`) |
| `SceneNavigator` | Scene transitions across core navigation scenes |
| `ScanSceneARBuilder` / `SolarSystemTargetRepair` | Idempotent AR target generation, composite `SolarSystem.prefab` assembly and XML dimension binding (`Listing 3`) |
| `SolarCards.xml` / `ARSolarsystem.xml` / `VenusCard.xml` | Authoritative `0.060000 m` physical Image Target datasets |

---

## Appendix B. Release checklist

- Confirm printed physical card width is `60 mm` (`0.060 m`) on matte card stock.
- Confirm each scene binds the intended Vuforia dataset XML and trackable name.
- Confirm every Image Target transform keeps unit local scale `(1, 1, 1)` and active state.
- Confirm serialized `ImageTargetBehaviour` width, height and aspect ratio match the dataset XML.
- Confirm `modelDiameter` (`0.03 m` Stage 1; `0.05 m` / `0.13 m` Stage 2) and content-root scale `(1, 1, 1)`.
- Confirm no hand-dragged duplicate models remain in enabled scenes.
- Verify tracking-found, tracking-lost, UI opening/closing and (in Stage 2) multi-card lab transitions.
- Repeat optical recognition, lighting tolerance and thermal stability checks on target Android hardware.

---

## Appendix C. Additional material

### Stage 2 component and code-listing index

| Component | Responsibility | Code listing |
| --- | --- | --- |
| `MainMenuPresentation` / `ARScanUIController` | Safe-area home screen, English onboarding prompts, gesture tutorial state and card-loss guidance | — |
| `VuforiaTargetController` / `ScanController` | Direct `Status.TRACKED` gating, `trackedContents` dictionary, `SleepTimeout.NeverSleep` and subsystem sync | `Listing 5` (§10.5) |
| `ScanPlanetContent` | Centered presentation root, union renderer scaling and rotation-invariant `VisualWorldBounds` / `BodyWorldBounds` | `Listing 2` (§5.2) |
| `GestureTutorialPreview` / `PlanetTapTarget` / `PlanetPinchScale` | Animated gesture demos, hold-vs-drag disambiguation and collider-free midpoint pinch raycasting | `Listing 8` (§10.8) |
| `PlanetAnnotations` / `PlanetPanelLayout` | Floating labels, left-side world-space profiles, obstacle rectangle subtraction and `SwitchPenalty` hysteresis | `Listing 8` (§10.8) |
| `GravityGuessRound` / `GravityJumpComparison` / `PlanetGravity` / `PlanetLab` / `OrbitRace` / `GravityStickFigure` | Responsive safe-area lab dock, POE state machine, NASA physics/winner rules, orbital race and procedural SDF stick-figure sprites | `Listing 6` (§10.6) |
| `ARSceneLighting` / `SunLampMath` | $d^2$-compensated Sun point lights, per-planet URP `RenderingLayerMask` isolation and `MaterialPropertyBlock` night-mask override | `Listing 7` (§10.7) |
| `SolarSystemAR.Tests` (7 EditMode fixtures) | 61 deterministic unit tests covering target lookup, kinematics, POE gating, layout, pinch raycasts and Sun-lamp geometry | `Listing 9` (§10.9) |

### Stage 2 release checks

- Confirm Build Settings enable `MainMenuScene` (0) and `ScanScene` (1), starting directly at the AstroScape home screen.
- Run the `SolarSystemAR.Tests` EditMode suite and record commit hash (`159da6d`), pass count (`61/61`) and date.
- Verify first-card gesture onboarding, second-card lab activation, all four POE experiments, Sun-card lighting, card-loss recovery and **End experience** reset.

> **Pending verification.** Test the final deck of `60 mm` printed cards under gallery lighting on the deployed Android tablet. Record touch ergonomics, recognition latency, frame rate and visitor-trial observations.

---

## Appendix D. Gameplay screenshots

### Starting the visit and learning to resize

*Unity Game View captures at `900 × 1200`. Card tracking was simulated in Play Mode with the camera background disabled.*

| ![Figure 6. AstroScape home screen](report_assets/fig06.png) | ![Figure 7. Two-finger resizing](report_assets/fig07.png) |
| --- | --- |
| **Figure 6. AstroScape home screen.** The *Start scanning* button takes the visitor directly to the shared `ScanScene`. | **Figure 7. Two-finger resizing.** The first lesson demonstrates pinch and spread; the visitor can practise on Earth or skip. |

### Practising movement and opening a profile

| ![Figure 8. Hold and drag](report_assets/fig08.png) | ![Figure 9. Earth's AR profile](report_assets/fig09.png) |
| --- | --- |
| **Figure 8. Hold and drag.** The second lesson demonstrates a `0.5 s` one-finger hold before translating the planet near its anchor. | **Figure 9. Earth's AR profile.** Tapping opens the world-space profile on the left while prompting the visitor to add the Mars card. |

### Making a prediction and reading the result

| ![Figure 10. Predicting a jump](report_assets/fig10.png) | ![Figure 11. Explaining the result](report_assets/fig11.png) |
| --- | --- |
| **Figure 10. Predicting a jump.** Scanning a second planet opens the bottom POE lab; choosing a prediction enables *Start jump*. | **Figure 11. Explaining the result.** After landing, the lab compares `0.50 m` (Earth) vs. `1.32 m` (Mars) and explains why weaker gravity jumps higher. |
