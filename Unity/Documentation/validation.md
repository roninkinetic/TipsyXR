# Quest port validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation passed.
- The EditMode suite passed **84 tests** with zero failures or skips. Coverage includes drink rules, checkpoint validation, replay and receipt handling, species-specific order routing, adaptive pacing, intentional drops, controller tracking and placement, XR fallback, and the minigames.
- The original guided-order review verified tracked pouring and release-to-serve. The polish review verified Shark's source sprite, tutorial gin, and payout. It also seated all ten regulars and routed fishing rewards to Angle and Fishman.
- The polish review verified playback of all three original tracks and the menu, settings, pour, pickup, and payout clips in Unity. The pour loop stopped on release.
- Three fast, accurate orders changed Steady to Busy and brought the next patron in five seconds. Two incorrect serves returned the pace to Steady without replacing the active ticket or shortening its target. Two long preparations then changed Steady to Relaxed and scheduled the next patron in 13 seconds. The timer paused while the Audio card was open.
- The comprehensive Play Mode review used simulated controllers to pour into the glass, miss and see the spill cue, align with the serve mat, and release exactly once. It also verified bottle recovery, restocking with an active drink, practice replay without a second payout, and desktop passthrough fallback with the order and drink intact.
- The updated minigames passed a complete tracked shake, both guided lemon cuts, an ice shave, five reels with the rod held, and an early exit that kept blood already added to the bottle.
- The shift review recreated the Unity bar from its checkpoint and confirmed the same patron, live ticket, partial drink, bottle stock, service pace, and queued fish patron. Shark practice kept the real checkpoint intact. It also verified a deliberate serve, a saved payout, and the recovery release leaving the order open.
- The recipe book opened to the current ticket, showed both cherries in Cherry Bomb, and displayed all seven ingredients of The King Slime. Render captures show the original ice and garnish art and the spectral glass effect.
- The scene review simulated application interruptions during shaking, cutting, ice shaving, fishing, and blood collection. Each activity suspended its timers or scoring until input returned.
- Play mode covered all five minigames through the bar controls. It completed both lemon cuts and the ice shave, caught a fish with five timed reels, refilled 210 mL of blood with ten timed hits, and blended a drink with the tracked shaker.
- The tracked-tool review repeated fruit cutting and ice shaving with the new 3D knife and shaver. Hovering or flipping the knife registered no cuts. The valid strokes granted both lemon garnishes and an ice ball.
- In the shaker's XR input path, slow strokes stayed below the green zone, fast strokes overshot, and a steady rhythm filled the gold bar and applied the shaken tag.
- Play mode renders show the original activity sprites, the bartender's guide, the 3D tools, the vertical shake meter, ingredient bands in mixed drinks, and the uniform fill after shaking.
- The Android development build produced an 88,563,140-byte `TipsyXR-Quest.apk` and compiled the spectral glass shader for the player.
- Package inspection verified the application ID `world.rke.tipsyxr`, version `0.1.0` (code `1`), ARM64, minimum API 32, target API 36, the VR launch category, and Quest 3 in the supported device list.
- APK SHA-256 `3B8F92F4AE76486AC44DC8FDBC1ECAFA4AA9B7B2D11CA52A083A9A1847CF1DDD`.
- The fork preserves all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`. The separate original checkout is clean.

On-device immersive rendering, passthrough composition, controller mappings, audio balance, resume and tracking behavior, physical reach, and sustained performance still need a headset test. [See the migration guide for the remaining port scope.](../../TIPSYXR.md)

The local APK is under `Builds/`. The latest screenshots are in `Builds/Shift-Review/`.
