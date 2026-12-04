# Quest port validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation passed.
- The EditMode suite passed **42 tests** with zero failures or skips. Coverage includes drink rules, XR mode fallback, the first patron, tracked shaker strokes, cutting depth and geometry, fishing, and blood collection.
- In Unity Play mode, simulated controllers completed Scott's guided order, poured 221.2 mL of gin, and earned $15 by releasing the glass on SERVE.
- Play mode covered all five minigames through the bar controls. It completed both lemon cuts and the ice shave, caught a fish with five timed reels, refilled 210 mL of blood with ten timed hits, and blended a drink with the tracked shaker.
- The tracked-tool review repeated fruit cutting and ice shaving with the new 3D knife and shaver. Hovering or flipping the knife registered no cuts. The valid strokes granted both lemon garnishes and an ice ball.
- In the shaker's XR input path, slow strokes stayed below the green zone, fast strokes overshot, and a steady rhythm filled the gold bar and applied the shaken tag.
- Play mode renders show the original activity sprites, the bartender's guide, the 3D tools, the vertical shake meter, ingredient bands in mixed drinks, and the uniform fill after shaking.
- The Android development build produced an 88,460,557-byte `TipsyXR-Quest.apk`.
- Package inspection verified the application ID `world.rke.tipsyxr`, version `0.1.0` (code `1`), ARM64, minimum API 32, target API 36, and the VR head-tracking feature.
- APK SHA-256 `A4FEE95A3C18F6083A44829C77BD8D0D6D610773BE6EB2419C9DB8716231C709`.
- The fork preserves all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`. The separate original checkout is clean.

On-device immersive rendering, passthrough composition, controller mappings, resume and tracking behavior, physical reach, and sustained performance still need a headset test. [See the migration guide for the remaining port scope.](../../TIPSYXR.md)

The local APK is under `Builds/`. Captures are under `Builds/Minigame-Review/` and `Builds/XR-Tool-Review/`.
