# TipsyXR

Unity port of [MHBoodram/GameDev](https://github.com/MHBoodram/GameDev), targeting a standalone Meta Quest 3 app with selectable **Immersive VR** and **Mixed Reality passthrough**.

The upstream Godot project is preserved byte-for-byte. All implementation is additive under [`Unity/`](Unity/). The upstream source revision is `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`.

## Current scope

The first playable port includes the original bar and its booth layout, Scott's animated pixel art, labelled bottles, layered shot glass, cursor and garnish sprites, and the original title art and Merchant Copy typeface. Props use the source art on view-facing planes with physical colliders for two-handed grabbing, tilt pouring, motion-based shaking, and serving. It includes all 26 recipe definitions and the ported composition and scoring rules. A desktop interaction preview is included.

VR and MR share the same bar and running drink and order state. MR enables Meta's OpenXR camera subsystem, uses a transparent camera background, and hides the enclosing room. If passthrough is unavailable, the game returns to immersive mode and explains why. Both modes are available on the Bar Setup card.

The Unity bar includes all five minigames from the Godot project. Scott guides the first order using the regular grab, pour, and serve controls. The Guide card explains the preparation labels and lets players replay their first order or a minigame lesson. Completion is remembered locally. The remaining port covers the full dialogue and story, the wider customer roster, shift scheduling, progression, and save migration. MR placement is adjustable for the current session.

| Minigame | Quest interaction and reward |
| --- | --- |
| Shake | Grip the 3D shaker and use short back-and-forth strokes. Build up the shaker icon, then keep it in the green zone until the gold progress bar fills. |
| Lemon cutting | Grip the 3D knife, lower its tip to the lemon, and draw it through the dotted guide. Lift between cuts to prepare a half or slices. |
| Ice shaving | Grip the 3D ice shaver and draw its edge along the green rim while preserving the red core. A clean shave adds an ice ball to the drink. |
| Fishing | Grip the rod and pull its trigger when the needle reaches gold. Five successful reels attract a fish patron. |
| Blood collection | Point at the original drop sprites and pull the trigger as each ring reaches its mark. Accurate hits replenish the blood bottle. |

The desktop preview uses mouse dragging for physical tools. Alternate **Q** and **E** as another way to shake, click **REEL** or press **Space** while holding the rod, and click blood drops to collect them. The original spectral effect is a finish, handled separately from the minigames.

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

- Grip: hold a nearby bottle or glass independently in either hand.
- Tilt a held bottle past its pouring threshold, above the glass mouth, to pour. Pouring outside the glass spills and depletes the bottle.
- Trigger: activate a pointed-at world button.
- Open **MINIGAMES > SHAKE** after adding two ingredients. Grip the shaker and adjust your rhythm so its icon stays in the green band for three seconds. The gold bar shows your progress.
- Release the drink in the green **SERVE** zone to submit the order.
- **PLACE BAR HERE**, **LOWER**, and **RAISE** adjust the virtual station without moving the tracked headset. Reset returns vessels to their positions relative to the adjusted station.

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

Next: validate the APK on Quest 3; tune reach/scale and passthrough lifecycle; port customer/dialogue/shift logic; replace prototype finish buttons with tools; port progression/saves; then profile, polish and prepare release signing. Existing Godot configuration/resource cleanup findings are recorded as migration context; no fixes were applied to the original files.

## Source attribution and reference documentation

Original game, art and recipe rules come from **MHBoodram/GameDev and its contributors**. Imported assets include a provenance manifest with source paths and SHA-256 hashes. The static GLB-to-OBJ conversion preserves geometry/base colors, while authored Godot shaders, lights, animation and PBR detail maps are not automatically translated. No license has been added that purports to relicense the upstream game or its assets.

- [Unity OpenXR Meta passthrough](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/features/camera.html)
- [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)
- [Unity OpenXR Meta graphics settings](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/graphics-settings.html)
- [Meta performance requirements](https://developers.meta.com/vr/resources/vrc-quest-performance-1/)
