# TipsyXR

Unity port of [MHBoodram/GameDev](https://github.com/MHBoodram/GameDev), targeting a standalone Meta Quest 3 app with selectable **Immersive VR** and **Mixed Reality passthrough**.

The upstream Godot project is preserved byte-for-byte. All implementation is additive under [`Unity/`](Unity/). The upstream source revision is `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`.

## Current scope

The Unity bar keeps the original booth layout, pixel-art patrons, labelled bottles, layered shot glass, garnish sprites, title art, and Merchant Copy typeface. Each seat has its own serving pad in front of the patron. Turn around to the bottle shelves and prep counter to pour and finish the drink, then carry it back to the patron. Props use physical colliders for hand-tracked grabs, tilt pouring, motion-based shaking, and serving. All 26 recipe definitions and the ported composition and scoring rules are included. A desktop interaction preview is available.

VR and MR share the same bar, drink, and current order. Both modes are on the Bar Setup card, which shows the active mode. At launch, the first tracked headset pose places the bar in front of the player at the saved height. TipsyXR restores the chosen mode on a tracked headset. The room stays visible until the Meta passthrough layer is ready. If passthrough stops, the opaque room returns while the app tries to recover it.

The Unity bar includes all five Godot minigames. Shark opens each new shift alone with an order for equal parts gin and rum. Shake it, pour it into a serving glass, then cut a lemon slice. Pick the slice up from the board and set it on the drink before serving. Once the tutorial ends, up to four regulars can each hold an open ticket. Select any patron's card to show their full recipe at the prep station. Serve the drink on that patron's named pad in any order. Winning a fishing round brings in Angle or Fishman at the next free seat. The Guide offers first-order practice and minigame lessons.

The shift resumes from a local checkpoint with its lineup, individual tickets and remaining patience, prepared drinks, shaker contents, cut fruit, bottle stock, cash, adaptive pace, and any fish patron waiting to be seated. Shark's replay uses separate practice contents and keeps the saved shift. Active minigame rounds can be restarted after relaunch, and rewards already credited to the drink or stock are saved. Ice and garnishes appear on the glass using the original sprites, and the spectral finish uses the original cyan and violet palette.

The original **Piano Saxophone** plays during bar service. The **Audio** card also offers **Piano Solo 1** and **Shop Theme**. Point at either volume slider, pinch thumb to index finger and drag left or right. The mix previews while you drag and saves each slider independently. Original cues cover selection, glass pickup, pouring, the shaker, cutting and shaving, blood collection, patron arrivals, and payouts.

### Adaptive service pace

A new shift starts at **Steady** after the tutorial. Three quick, accurate first-attempt orders move the pace one step faster. Two preparation-heavy orders or repeated incorrect submissions can slow it. Each patron has a visible patience meter and countdown. Complex orders get more time, and a patron leaves when their own meter empties. Timers pause during menus, help cards, tracking interruptions, and Shark's practice lesson. The service card shows the pace and number of open orders.

| Pace | Base preparation goal | Patron arrival delay |
| --- | ---: | ---: |
| Relaxed | 105 seconds | 13 seconds |
| Steady | 80 seconds | 8 seconds |
| Busy | 65 seconds | 5 seconds |

**Ticket** cycles the recipe shown at the prep station. **Skip** dismisses the selected patron's order. A new arrival takes the free seat after the current arrival delay.

### Menu difficulty

Open **Menu** on the Bar Setup card to choose **Adaptive**, **Easy**, **Medium**, or **Hard**. The saved default, Adaptive, uses the service pace to pick the recipe pool. A fixed difficulty keeps the chosen pool while timing still adapts to recent service. The card shows which menu is active and how many recipes it offers.

| Menu | Original recipes | Adaptive at |
| --- | ---: | --- |
| Easy | 9 | Relaxed |
| Medium | 18 | Steady |
| Hard | 26 | Busy |

Each larger menu includes the recipes from the smaller menus. Changes apply to the next order. **This Order** in the recipe book can still open the active ticket after a menu change. Fish Oil counts toward all three menus and becomes available through fishing.

### Bartending minigames

| Minigame | Quest interaction and reward |
| --- | --- |
| Shake | Pour bottles directly into the shaker, or fill a glass and tip it into the shaker. With two different ingredients in the shaker, pick it up and use short back-and-forth strokes. Stay in the green zone until the gold bar fills, then tip the shaker over a glass. |
| Lemon cutting | Pick up the knife or select **CUT HALF** or **CUT SLICE**. Lower the blade until the gold contact ring appears, then cut straight through the dotted guide. Pick up the cut fruit from the board and release it over the chosen glass when the fruit glows green. |
| Ice shaving | Pick up the 3D shaver and use short strokes along the remaining green rim. Keep the red core intact to add ice. |
| Fishing | Pick up the rod to start the round. Select **REEL** with your free hand when the needle reaches gold. Five successful reels attract a fish patron. |
| Blood collection | Select **COLLECT BLOOD** on the drink shelf. Point at each drop and pinch thumb to index finger while its moving ring is gold. Successful hits credit the bottle immediately, including when leaving the round early. |

Minigames pause their timers and ignore scoring input when tracked controls are interrupted. The desktop preview uses mouse dragging for physical tools. Alternate **Q** and **E** as another way to shake, click **REEL** or press **Space** while holding the rod, and click blood drops to collect them.

## Open and run

1. Open `Unity/` through Unity Hub with **Unity 6000.5.10f1** and Android Build Support, including SDK/NDK and OpenJDK.
2. Let Package Manager resolve the pinned dependencies.
3. Open `Assets/TipsyXR/Scenes/TipsyXR.unity` and press Play. Scene contents are built by `BarBootstrap` at runtime.
4. Use **TipsyXR > Configure Quest project** to regenerate settings if necessary.

Pinned stack includes URP 17.5.0, OpenXR 1.17.1, Unity OpenXR Meta 2.5.1, XR Hands 1.7.2, AR Foundation 6.5.0, XR Management 4.6.1, and Input System 1.20.0. `Packages/packages-lock.json` records transitive dependencies.

### Desktop preview

- WASD/arrows: move; right mouse drag: look.
- Left mouse: select a button or hold/drag an object; release to drop.
- Mouse wheel: change held-object reach.
- Hold **T** while holding a bottle to tilt/pour; release T to bring it upright.

Desktop preview starts without an XR loader. For a connected Quest Link headset, use **TipsyXR > Enable Quest Link preview**, then enter Play mode. Use **Enable desktop preview** to switch back. Passthrough over Link additionally requires Meta's developer runtime/passthrough settings.

### Quest hand tracking

- Enable hand tracking on the headset and put down the controllers. Menus posted on the bar say **Point & Pinch to Click**. Aim and pinch thumb to index finger to select a button.
- Turn the back of your left hand toward you and tap **MENU** with your right index finger. When a centered menu says **Touch to Click**, use your fingertip on its buttons. **PLACE BAR** brings the station in front of you. **VR WALK** toggles between 2× horizontal travel and 1× in Immersive VR. Passthrough follows your physical steps. The Audio sliders use a point, pinch, and drag gesture. Tap the wrist button again to close the menu.
- The white hands use Unity XR Hands’ articulated Meta Quest sample meshes at 20% opacity. The meshes import locally from the pinned package.
- Pinch thumb to middle finger to pick up a prop. Aim first to pull a bottle or glass into your hand from up to 3.10 m away. Open that pinch to release the prop.
- Release a bottle or glass close to a counter or shelf to set it upright. Parked drinks stay in place when bumped and can be picked up again.
- Turn around to prep. The **PREP TICKETS** board on the left lists all open drinks by patron and seat. Select a row to see its ratios and finishes. Move a clean glass from the shelf to the worktop and another appears. Pick up a glass or pour into it to choose it for finishing. The fill guide follows that glass and shows the selected ticket's goal and spill feedback.
- Tip a held glass into the rear sink. The stream follows the rim while the glass stays tipped over the basin and splashes inside the drain. Deliberately releasing a glass over the basin empties it with a splash. Tilt a bottle above the glass to pour, and use a shallow angle for a slower top-up.
- For draft beer, use the tap on the left prep counter under the drink shelf. Hold a glass under the spout with one hand. Pinch the handle with the other hand and pull it toward you, then release to stop the flow. The drip tray catches beer when there’s no glass under the spout.
- The shaker, knife, ice shaver, and fishing rod start on the rear prep bar. The shaker keeps its angle when you pick it up and settles where you set it down on the counter. The other tools return to their holders on release. Pick up a tool to start its activity or use **MINIGAMES** to open the lessons.
- Pick an olive from the labeled glass between the shaker and sink. Release it over an upright serving glass. The holder restocks when an olive is used.
- Keep the hand holding the glass in view as you turn back to the patron. Seats are numbered 1–4 from left to right. Hold the upright glass over the pad with the matching number and name. Open the pinch when the pad says **RELEASE**. A rejected drink stays on the pad while the notice lists corrections. Glasses placed at empty seats stay intact.
- **PLACE BAR**, **LOWER**, and **RAISE** adjust the station without moving the tracked headset. Height calibration is saved on the headset. **RESTOCK** returns the tools and fruit to their holders and refills the bottles and draft tap while preserving the drink. **RESET DRINK** empties the glass and shaker.

## Build and validate

PowerShell from the fork root (override `-Editor` if Unity is elsewhere):

```powershell
.\Unity\Tools\run_unity.ps1 -Action Setup
.\Unity\Tools\run_unity.ps1 -Action Test
.\Unity\Tools\run_unity.ps1 -Action Preview
.\Unity\Tools\run_unity.ps1 -Action Build
```

The build action produces a development APK at `Unity/Builds/TipsyXR-Quest.apk`. It targets Android ARM64/IL2CPP, Vulkan, single-pass instanced rendering, and a minimum API level of 32. Builds, logs and Unity caches are ignored by Git. Signing for store distribution is not configured.

Enable headset Developer Mode, authorize USB debugging, and install with `adb install -r <apk path>`. Device validation covers both launch choices, switching with a partial drink, hand tracking loss and resume, two-hand ownership, placement and height adjustment, repeated orders, and Unity frame timing during busy service. The first engineering target is sustained 72 rendered frames per second.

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

The original is a Godot 4.6 fantasy bartending game written primarily in GDScript. The Unity port keeps the 3D bar and pixel art together, with a shared stereo sprite plane per held prop and paper controls placed around the bar. The original shot-glass layers mask a pixel-stepped fill driven by drink composition. The camera follows the headset, and interaction uses hand pinches and world-space controls. Material splits, transparent art, and stereo performance still need device profiling.

Future port work includes Quest 3 validation, reach and scale tuning, passthrough lifecycle testing, authored dialogue and campaign shift logic, remaining physical tools, progression, and release signing.

## Source attribution and reference documentation

Original game, art, audio, and recipe rules come from **MHBoodram/GameDev and its contributors**. The art and audio provenance manifests record source paths and SHA-256 hashes. The Unity mesh export preserves the original base colors and adjusts the duplicate faucet and service slab where they overlap the XR station. Authored Godot shaders, lights, and PBR detail maps require separate porting.

- [Unity OpenXR Meta passthrough](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/features/camera.html)
- [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html)
- [Unity OpenXR Meta graphics settings](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/graphics-settings.html)
- [Meta performance requirements](https://developers.meta.com/vr/resources/vrc-quest-performance-1/)
