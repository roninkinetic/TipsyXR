# Quest port validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation passed.
- The EditMode suite passed **60 tests** with zero failures or skips. Coverage includes drink rules, replay and receipt handling, species-specific order routing, adaptive service pace, remote and interrupted grips, XR mode fallback, shaking, cutting, fishing, and blood collection.
- The original guided-order review verified tracked pouring and release-to-serve. The polish review verified Shark's source sprite, tutorial gin, and payout. It also seated all ten regulars and routed fishing rewards to Angle and Fishman.
- The polish review verified playback of all three original tracks and the menu, settings, pour, pickup, and payout clips in Unity. The pour loop stopped on release.
- Three fast, accurate orders changed Steady to Busy and brought the next patron in five seconds. Two incorrect serves returned the pace to Steady without replacing the active ticket or shortening its target. Two long preparations then changed Steady to Relaxed and scheduled the next patron in 13 seconds. The timer paused while the Audio card was open.
- The comprehensive Play Mode review used simulated controllers to pour into the glass, miss and see the spill cue, align with the serve mat, and release exactly once. It also verified bottle recovery, restocking with an active drink, practice replay without a second payout, and desktop passthrough fallback with the order and drink intact.
- The updated minigames passed a complete tracked shake, both guided lemon cuts, an ice shave, five reels with the rod held, and an early exit that kept blood already added to the bottle.
- Play mode covered all five minigames through the bar controls. It completed both lemon cuts and the ice shave, caught a fish with five timed reels, refilled 210 mL of blood with ten timed hits, and blended a drink with the tracked shaker.
- The tracked-tool review repeated fruit cutting and ice shaving with the new 3D knife and shaver. Hovering or flipping the knife registered no cuts. The valid strokes granted both lemon garnishes and an ice ball.
- In the shaker's XR input path, slow strokes stayed below the green zone, fast strokes overshot, and a steady rhythm filled the gold bar and applied the shaken tag.
- Play mode renders show the original activity sprites, the bartender's guide, the 3D tools, the vertical shake meter, ingredient bands in mixed drinks, and the uniform fill after shaking.
- The Android development build produced an 88,529,637-byte `TipsyXR-Quest.apk`. Unity's build report lists all three original music tracks in the package.
- Package inspection verified the application ID `world.rke.tipsyxr`, version `0.1.0` (code `1`), ARM64, minimum API 32, target API 36, and the VR head-tracking feature.
- APK SHA-256 `95699FDD77126ADEB154213E578BCF1DC16FFD60E7712205D0710DB686AD8675`.
- The fork preserves all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`. The separate original checkout is clean.

On-device immersive rendering, passthrough composition, controller mappings, audio balance, resume and tracking behavior, physical reach, and sustained performance still need a headset test. [See the migration guide for the remaining port scope.](../../TIPSYXR.md)

The local APK is under `Builds/`. The latest screenshots are in `Builds/Comprehensive-Review/`.
