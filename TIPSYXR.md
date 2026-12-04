# TipsyXR

Unity port of [MHBoodram/GameDev](https://github.com/MHBoodram/GameDev), targeting a standalone Meta Quest 3 app with selectable **Immersive VR** and **Mixed Reality passthrough**.

The upstream Godot project is preserved byte-for-byte. All implementation is additive under [`Unity/`](Unity/). The upstream source revision is `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`.

## Current scope

This is the first playable port, not the complete original campaign. It includes a meter-scale bar, the original environment and Scott artwork, independent controller grabs, finite bottles, tilt-driven pouring, a glass with visible fill, motion-based shaking, an order/serve/payout loop, all 26 recipe definitions, and the ported composition/scoring rules. A desktop interaction preview is included.

VR and MR share the same bar and running drink/order state. MR enables Meta's OpenXR camera subsystem, uses a transparent camera background, and hides only the enclosing room. Unsupported passthrough falls back to immersive mode with an explanatory message. The player selects a mode on launch and can switch later. The last choice is displayed, without automatically turning on passthrough.

**Not ported yet:** the full dialogue/story flow, all customers/species behavior, shift scheduling/patience/quota, progression/shop/save migration, and physical cutting/fishing/blood/spectral minigames. Garnishes and special processing currently use clearly marked prototype finish buttons. MR placement is session-local and manually adjustable; room meshing, real-world occlusion and persistent spatial anchors are future work. Scoring carries the core drink formulas; NPC-specific modifier/payout systems remain to be ported.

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
- Shake a filled, held glass with several deliberate reversals to apply the shaken tag.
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

The original is a Godot 4.6, predominantly GDScript, fantasy bartending game. It uses camera-relative mouse dragging, forced camera motion, layered sprite vessels, screen-space UI and GPU liquid compute. Those presentation systems need Unity/XR replacements; the gameplay definitions are the main reusable source. The original bar GLB is modest in polygon count, but material splits, transparent art and liquid simulation still require device profiling. The Unity slice uses simpler vessel meshes and liquid fill instead of the original compute simulation.

Next: validate the APK on Quest 3; tune reach/scale and passthrough lifecycle; port customer/dialogue/shift logic; replace prototype finish buttons with tools; port progression/saves; then profile, polish and prepare release signing. Existing Godot configuration/resource cleanup findings are recorded as migration context; no fixes were applied to the original files.

## Source attribution and reference documentation

Original game, art and recipe rules come from **MHBoodram/GameDev and its contributors**. Imported assets include a provenance manifest with source paths and SHA-256 hashes. The static GLB-to-OBJ conversion preserves geometry/base colors, while authored Godot shaders, lights, animation and PBR detail maps are not automatically translated. No license has been added that purports to relicense the upstream game or its assets.

- [Unity OpenXR Meta passthrough](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/features/camera.html)
- [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)
- [Unity OpenXR Meta graphics settings](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/graphics-settings.html)
- [Meta performance requirements](https://developers.meta.com/vr/resources/vrc-quest-performance-1/)
