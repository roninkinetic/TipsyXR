# TipsyXR

Unity port of [MHBoodram/GameDev](https://github.com/MHBoodram/GameDev), targeting a standalone Meta Quest 3 app with selectable **Immersive VR** and **Mixed Reality passthrough**.

The upstream Godot project is preserved byte-for-byte. All implementation is additive under [`Unity/`](Unity/). The upstream source revision is `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`.

## Current scope

The Unity bar keeps the original booth layout, pixel-art patrons, labelled bottles, layered shot glass, cursor and garnish sprites, title art, and Merchant Copy typeface. Props use physical colliders for two-handed grabbing, tilt pouring, motion-based shaking, and serving. All 26 recipe definitions and the ported composition and scoring rules are included. A desktop interaction preview is available.

VR and MR share the same bar, drink, and current order. Both modes are on the Bar Setup card, which shows the active mode. TipsyXR restores the chosen mode on a tracked headset. If the passthrough provider stops, the opaque room returns while the app tries to recover it. Immersive VR remains available if recovery fails.

The Unity bar includes all five Godot minigames. Shark orders the tutorial gin, the ten regular patrons rotate through service, and winning a fishing round brings in Angle or Fishman. Species-specific recipes wait for an eligible patron. **Recipes** opens to the current ticket and lets players browse all 26 drinks, including ingredient ratios and required finishes. The Guide explains preparation labels and offers first-order practice and minigame lessons.

The shift resumes from a local checkpoint with its current patron, ticket, drink, bottle stock, cash, adaptive pace, and any fish patron waiting to be seated. Shark's replay uses a separate practice drink and keeps the saved shift. Active minigame rounds can be restarted after relaunch, and rewards already credited to the drink or stock are saved. Ice and garnishes appear on the glass using the original sprites, and the spectral finish uses the original cyan and violet palette.

The original **Piano Saxophone** plays during bar service. The **Audio** card under Bar Setup also offers **Piano Solo 1** and **Shop Theme**, with separate music and effects volume controls. Original cues cover selection, glass pickup, pouring, the shaker, cutting and shaving, blood collection, patron arrivals, and payouts.

### Adaptive service pace

A new shift starts at **Steady** after the tutorial. Three quick, accurate first-attempt orders move the pace one step faster. Two preparation-heavy orders or repeated incorrect submissions can slow it. The service card shows the current preparation goal, the time until the next patron, and the reason when the pace changes. Goals allow more time for recipes with extra steps. Orders stay open when the goal elapses, and the preparation clock pauses for help cards, tracking interruptions, long idle gaps, and the tutorial.

| Pace | Base preparation goal | Next patron after service |
| --- | ---: | ---: |
| Relaxed | 105 seconds | 13 seconds |
| Steady | 80 seconds | 8 seconds |
| Busy | 65 seconds | 5 seconds |

**Next Order** seats the next patron immediately after a successful serve. **Skip Order** advances from an open ticket.

| Minigame | Quest interaction and reward |
| --- | --- |
| Shake | Grip the 3D shaker and use short back-and-forth strokes. Build up the shaker icon, then keep moving in the green zone until the gold progress bar fills. |
| Lemon cutting | Grip the 3D knife and lower its tip until the gold contact ring appears. Follow the dotted guide and lift between cuts. |
| Ice shaving | Grip the 3D shaver and use short strokes along the remaining green rim. Keep the red core intact to add ice. |
| Fishing | Grip the rod to start the round. Pull its trigger when the needle reaches gold. Five successful reels attract a fish patron. |
| Blood collection | Pull the trigger as each ring reaches its mark. Successful hits credit the bottle immediately, including when leaving the round early. |

Minigames pause their timers and ignore scoring input when tracked controls are interrupted. The desktop preview uses mouse dragging for physical tools. Alternate **Q** and **E** as another way to shake, click **REEL** or press **Space** while holding the rod, and click blood drops to collect them.

## Open and run

1. Open `Unity/` through Unity Hub with **Unity 6000.5.10f1** and Android Build Support, including SDK/NDK and OpenJDK.
2. Let Package Manager resolve the pinned dependencies.
3. Open `Assets/TipsyXR/Scenes/TipsyXR.unity` and press Play. Scene contents are built by `BarBootstrap` at runtime.
4. Use **TipsyXR > Configure Quest project** to regenerate settings if necessary.

Pinned stack: URP 17.5.0, OpenXR 1.17.1, Unity OpenXR Meta 2.5.1, AR Foundation 6.5.0, XR Management 4.6.1, Input System 1.20.0. `Packages/packages-lock.json` records transitive dependencies.

### Desktop preview

- WASD/arrows: move; right mouse drag: look.
- Left mouse: select a button or hold/drag an object; release to drop.
- Mouse wheel: change held-object reach.
- Hold **T** while holding a bottle to tilt/pour; release T to bring it upright.

Desktop preview starts without an XR loader. For a connected Quest Link headset, use **TipsyXR > Enable Quest Link preview**, then enter Play mode. Use **Enable desktop preview** to switch back. Passthrough over Link additionally requires Meta's developer runtime/passthrough settings.

### Quest controls

- Grip to pick up a nearby prop. Point and grip to pull a bottle or glass within controller range into your hand.
- Tilt above the glass to pour. A shallow pouring angle gives a slower top-up. The fill guide shows the current fill, ticket goal, and spill feedback.
- Press the trigger to activate a world button you are pointing at.
- Open **MINIGAMES > SHAKE** after adding two ingredients. Grip the shaker and adjust your rhythm so its icon stays in the green band for three seconds. The gold bar shows your progress.
- Hold the upright glass over **SERVE** until the coaster says **RELEASE**, then intentionally let go to submit the drink.
- **PLACE BAR**, **LOWER**, and **RAISE** adjust the station without moving the tracked headset. Height calibration is saved on the headset. Dropped tools return automatically, and **RESTOCK** returns the tools and refills the house bottles while preserving the drink. **RESET DRINK** empties the glass.

## Build and validate

PowerShell from the fork root (override `-Editor` if Unity is elsewhere):

```powershell
.\Unity\Tools\run_unity.ps1 -Action Setup
.\Unity\Tools\run_unity.ps1 -Action Test
.\Unity\Tools\run_unity.ps1 -Action Preview
.\Unity\Tools\run_unity.ps1 -Action Build
```

The build action produces a development APK at `Unity/Builds/TipsyXR-Quest.apk`. It targets Android ARM64/IL2CPP, Vulkan, single-pass instanced rendering, and a minimum API level of 32. Builds, logs and Unity caches are ignored by Git. Signing for store distribution is not configured.

Enable headset Developer Mode, authorize USB debugging, and install with `adb install -r <apk path>`. Device validation must cover both launch choices, switching while holding/partially filling a glass, tracking loss/resume, two-hand ownership, placement/height reset, repeated orders and busy-scene sustained performance. The first engineering target is sustained 72 rendered frames per second; desktop rendering does not validate that target.

## Layout

| Path | Purpose |
| --- | --- |
| `Unity/Assets/TipsyXR/Runtime/Domain` | Engine-independent recipes, drink composition and scoring |
| `Unity/Assets/TipsyXR/Runtime/Interaction` | Tracked hands, object ownership and desktop adapter |
| `Unity/Assets/TipsyXR/Runtime/Gameplay` | Pouring, visible fill, shake gestures, serving and orders |
| `Unity/Assets/TipsyXR/Runtime/XR` | Head tracking, VR/MR lifecycle and station placement |
| `Unity/Assets/TipsyXR/Runtime/UI` | Controller-selectable world buttons |
| `Unity/Assets/TipsyXR/Editor` | Repeatable configuration, builds and runtime preview |
| `Unity/Assets/TipsyXR/Tests` | Domain and integration regression tests |
| `Unity/Tools/import_upstream_assets.py` | Reproducible static-art conversion; generated output is committed |

## Upstream review and next milestones

The original is a Godot 4.6 fantasy bartending game written primarily in GDScript. The Unity port keeps the 3D bar and pixel art together, with a shared stereo sprite plane per held prop and paper controls placed around the bar. The original shot-glass layers mask a pixel-stepped fill driven by drink composition. The camera follows the headset, and interaction uses tracked grips and world-space controls. Material splits, transparent art, and stereo performance still need device profiling.

Future port work includes Quest 3 validation, reach and scale tuning, passthrough lifecycle testing, authored dialogue and campaign shift logic, remaining physical tools, progression, and release signing.

## Source attribution and reference documentation

Original game, art, audio, and recipe rules come from **MHBoodram/GameDev and its contributors**. The art and audio provenance manifests record source paths and SHA-256 hashes. The static GLB-to-OBJ conversion preserves geometry and base colors. Authored Godot shaders, lights, and PBR detail maps require separate porting.

- [Unity OpenXR Meta passthrough](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/features/camera.html)
- [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)
- [Unity OpenXR Meta graphics settings](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/graphics-settings.html)
- [Meta performance requirements](https://developers.meta.com/vr/resources/vrc-quest-performance-1/)
