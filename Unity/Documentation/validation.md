# Quest port validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation passed.
- The EditMode suite passed **181 tests** with zero failures or skips. Coverage includes independent tickets and payouts, exact serve corrections, hand-picked olives, 2× horizontal movement and tracking interruptions, seat timers, first-order preparation, shaker routes, fruit cutting, draft drainage, and sink effects.
- The first-order Play Mode review started with Shark alone, rejected drinks missing the shake or slice, shook and returned the drink to a glass, cut all four strokes, and delivered the slice by hand. A release over the shaker returned the slice to the cutting board. Only Shark's pad served the drink. The tutorial completed before paced arrivals began across the four regular seats.
- The four-patron Play Mode review served seats four and two out of order while the selected and other waiting tickets kept their recipes. It confirmed a shared payout, independent seat refills, distinct visible meter levels, Guide pause, and an isolated timeout. A fresh bar instance restored the remaining patience, seats, tickets, and shift totals.
- The prep and reach Play Mode review checked 3.10 m hand-grab and 6 m selection settings, centered **PLACE BAR** and **VR WALK** controls, all four numbered recipes on the rear board, two-handed olive pickup and restock, and a real rejected pad release that kept the glass and named missing and extra ingredients.
- The patron replay review used the clean shelf glass for practice and verified that exiting restored the live order and its prepared worktop glass.
- The earlier polish review verified the original patrons and routed fishing rewards to Angle and Fishman.
- The polish review verified playback of all three original tracks and the menu, settings, pour, pickup, and payout clips in Unity. The pour loop stopped on release.
- Three fast, accurate orders changed Steady to Busy and brought the next patron in five seconds. Two incorrect serves returned the pace to Steady without replacing the active ticket or shortening its target. Two long preparations then changed Steady to Relaxed and scheduled the next patron in 13 seconds. The timer paused while the Audio card was open.
- The comprehensive Play Mode review used simulated controllers to pour into the glass, miss and see the spill cue, align with the serve mat, and release exactly once. It also verified bottle recovery, restocking with an active drink, practice replay without a second payout, and desktop passthrough fallback with the order and drink intact.
- The updated minigames passed a complete tracked shake, both guided lemon cuts, an ice shave, five reels with the rod held, and an early exit that kept blood already added to the bottle.
- The equipment rack Play Mode review checked that the shaker, knife, ice shaver, and fishing rod can be picked up at the prep counter, and that the blood collection shortcut opens its activity. Returning the shaker to its dock and picking it back up preserved an active attempt.
- The shaker transfer Play Mode review confirmed that an angled hand picked up the shaker without changing its upright dock angle. It poured a layered glass into the shaker and, in a separate batch, poured the bottles directly into it. Both batches were shaken and returned to a serving glass with their ingredient volumes and shaken state intact. Only the ticket’s ingredients and the shaker displayed tutorial highlights. The shake target spans 30–70%, and the blood ring turns gold across its wider acceptance window.
- The cut fruit Play Mode review completed a lemon half and all four slice strokes. Each result appeared in the tray. A high release returned the piece, while a close release added it once to the chosen glass, including a glass held in the other hand. Unused pieces round-tripped in the checkpoint.
- The shift review recreated the Unity bar from its checkpoint and confirmed the same patron, live ticket, partial drink, bottle stock, service pace, and queued fish patron. Shark practice kept the real checkpoint intact. It also verified a deliberate serve, a saved payout, and the recovery release leaving the order open.
- The recipe book opened to the current ticket, showed both cherries in Cherry Bomb, and displayed all seven ingredients of The King Slime. Render captures show the original ice and garnish art and the spectral glass effect.
- The menu Play Mode review moved Adaptive from 18 to 26 recipes after three quick serves, then to 9 after repeated corrections. Selecting fixed tiers showed 9, 18, and 26 recipes. A Hard ticket stayed open after switching to Easy, and its recipe remained available while browsing the nine Easy recipes. The subsequent order used Easy. Desktop passthrough fallback preserved the partial drink and ticket.
- The layout Play Mode review verified shelf support for the seven bottles and working colliders on both counters. It checked that the tap on the left prep counter filled a glass held in the other hand, drained into its tray without a glass, and closed when released. It opened the rear prep tools and carried a 225 mL drink from the rear worktop to the front coaster, where it recorded one serve and one $15 payout.
- The placement review released a tilted bottle and glass above the rear worktop and confirmed they settled upright on their bases. The patron review confirmed the worktop covers the torso cut while the original sprite remains visible above the bar.
- The final handling review moved a held glass into the sink and onto the coaster, then released on the same frame in each case. The sink drained the intended glass, and the coaster recorded exactly one serve and payout. The two-handed tap and desktop menu input hints also passed the Play Mode review.
- The final Play Mode review removed a glass from the shelf and found exactly one clean replacement. It filled two glasses independently, saved them separately, emptied one with an intentional sink drop and served the other. A simulated index pinch dragged the Music slider through the world-space menu, updated the level while held, and saved it on release while Effects kept its original level.
- The sink animation review verified that releasing a glass over the basin splashed and that tipping a held glass streamed from the rim into the drain. The stream stayed attached across 17 cm of glass movement and a change in tilt, stopped when the glass left the basin, and splashed inside throughout. The tipped glass stayed held and the other drink stayed full.
- The game menu opened in the center of the view from both counters and held its position as the camera moved. Simulated fingertips selected buttons after approaching the card and required a fresh approach before selecting again. Pinch still controlled the volume sliders. Audio and difficulty opened at the same location and returned to their counter positions when closed. The prep clock paused while the game menu was open and resumed on close.
- The Unity export lowers the original front slab by 5 cm and sets its near edge behind the playable counter’s front lip. The rear imported slab already sits 10 cm below its worktop. The export trims the duplicate faucet that crossed the bottle art, and the right shelf spaces the original sprites by their visible widths. Held bottle art writes depth at opaque pixels, and each glass sorts with its ice and garnishes.
- The tracked-hand importer loaded both Meta Quest sample meshes with 26 joint references per hand. The generated white material stores alpha 0.20, and the Android build compiled its transparent shader for Vulkan.
- The scene review simulated application interruptions during shaking, cutting, ice shaving, fishing, and blood collection. Each activity suspended its timers or scoring until input returned.
- Play mode covered all five minigames through the bar controls. It completed both lemon cuts and the ice shave, caught a fish with five timed reels, refilled 210 mL of blood with ten timed hits, and blended a drink with the tracked shaker.
- The tracked-tool review repeated fruit cutting and ice shaving with the new 3D knife and shaver. Hovering or flipping the knife registered no cuts. The valid strokes granted both lemon garnishes and an ice ball.
- In the shaker's XR input path, slow strokes stayed below the green zone, fast strokes overshot, and a steady rhythm filled the gold bar and applied the shaken tag.
- Play mode renders show the original activity sprites, the bartender's guide, the 3D tools, the vertical shake meter, ingredient bands in mixed drinks, and the uniform fill after shaking.
- The Android development build produced a 109,913,416-byte `TipsyXR-Quest.apk` and compiled the pixel prop, guidance glow, translucent hand, and olive glass shaders for the player.
- Package inspection verified the application ID `world.rke.tipsyxr`, version `0.1.0` (code `1`), ARM64, minimum API 32, target API 36, the VR launch category, required hand tracking with the Meta permission, and Quest 3 in the supported device list.
- APK SHA-256 `20F0B403038B77583338B2F3C301E8CE3132333C0468FAF5BE8DC181D76BB207`.
- The fork preserves all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`. The separate original checkout is clean.

The local APK is under `Builds/`. The rear prep render is `Builds/Prep-Reach-Review/rear-prep-tickets-and-olives.png`. The patron renders are `Builds/Patron-Patience-Review/01-shark-tutorial.png` before the first serve and `Builds/Patron-Patience-Review/02-four-patrons.png` after all four regular patrons arrive.

## Quest 3 results

The touch-menu APK ran on a physical Quest 3 with Oculus OpenXR and Vulkan. The wearer opened the wrist menu and used the centered touch controls to switch to Passthrough and back to Immersive VR. The log reported a running Meta camera, a tracking AR session and a transparent composition background in Passthrough. It recorded two visible tracked hand meshes and a hand-tracked pour at the rear counter. In steady five-second windows, Unity reported about 72 fps in both modes. Full-shift responsiveness, the complete set of hands-only minigames and compositor performance need a longer device run.

The draft tap and revised sink APK installed and ran on the same Quest 3. Quest diagnostics recorded disposal by tipping a held glass in Immersive VR and a switch into and out of Passthrough. The Unity Play Mode review checked the stream and splash positions frame by frame. The APK with upright placement and the lower patron anchor also installed and cold-launched on that headset.

A subsequent APK rejected Passthrough because Unity’s OpenXR feature refresh picked up an orphaned duplicate with Composition Layers disabled. The asset now contains only the settings and features referenced by the package. Android builds check the required composition, session, and camera features. On Quest 3, the repaired build entered Passthrough with a tracking Meta camera and a transparent composition background. The wearer confirmed the physical room was visible again.

On the shaker handling build, Quest 3 diagnostics kept the shaker assigned to the same hand throughout a return pour while the glass fill rose from 54 mL to 250 mL.

The four-patron, serving-pad, and independent-order builds installed and cold-launched on the connected Quest 3 while retaining its saved shift. The first-order, out-of-order serving, and impatience checks used Unity Play Mode hand simulation.

The reach and prep update installed and cold-launched on Quest 3. Unity tests measured room-scale translation and exercised the olive and prep interactions. The earlier gameplay capture showed hand-tracked pours and sink disposal.

## Quest device check

With USB debugging authorized and the development APK installed, run this from the fork root. The first command inspects the connected device and its installed package. The second launches a diagnostics session and saves this run's Unity logs under `Unity/Logs/`.

```powershell
.\Unity\Tools\check_quest.ps1
.\Unity\Tools\check_quest.ps1 -Launch -CaptureSeconds 60
```

Use `-Serial` with multiple devices or `-Restart` with `-Launch` to restart an existing TipsyXR process. During capture, tap the left-hand **Menu** badge with the right index finger and use the centered menu to switch modes. Turn around to prep a drink, carry it to the front counter, then pause and resume. The log records OpenXR display status, tracked headset and hands, visible hand meshes, wrist menu state, passthrough provider and session state, the held props, fill, serves, focus, and five-second Unity frame-time samples.

Confirm the room renders in immersive mode and the physical room is visible behind the virtual bar in passthrough. The device log measures application state and Unity frame cadence. Physical reach, visual composition, and compositor performance require headset observation or a Quest performance profiler.
