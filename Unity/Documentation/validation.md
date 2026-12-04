# Quest port validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation passed.
- The EditMode suite passed **35 tests** with zero failures or skips. Coverage includes drink rules, XR mode fallback, the first patron, cutting strokes, fishing, and blood collection.
- In Unity Play mode, simulated controllers completed Scott's guided order, poured 221.2 mL of gin, and earned $15 by releasing the glass on SERVE.
- Play mode covered all five minigames through the bar controls. It completed both lemon cuts and the ice shave, caught a fish with five timed reels, refilled 210 mL of blood with ten timed hits, and blended a drink with the tracked shaker.
- Play mode renders show the original activity sprites, the bartender's guide, ingredient bands in mixed drinks, and the uniform fill after shaking.
- The Android development build produced an 88,435,874-byte `TipsyXR-Quest.apk`.
- Package inspection verified the application ID `world.rke.tipsyxr`, version `0.1.0` (code `1`), ARM64, minimum API 32, target API 36, and the VR head-tracking feature.
- APK SHA-256 `9E2222B4FF816C494B19D4D32CECD5B28BF4CD0360CC2402C98F1072716F9923`.
- The fork preserves all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc`. The separate original checkout is clean.

On-device immersive rendering, passthrough composition, controller mappings, resume and tracking behavior, physical reach, and sustained performance still need a headset test. [See the migration guide for the remaining port scope.](../../TIPSYXR.md)

The local APK and Play mode captures are under `Builds/` and `Builds/Minigame-Review/`.
