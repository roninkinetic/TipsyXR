# First playable validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation: passed.
- EditMode suite: **22 passed, 0 failed, 0 skipped** (drink rules, composition, hand ownership, serving/payout, pour acceptance, placement/reset and mode fallback).
- Desktop Play mode rendered the eight original bottle sprites, layered glass, Scott, and the finish icons. Simulated grips poured 221.2 mL without spill. Releasing the glass on SERVE paid $15 for one order.
- Android development build succeeded. `TipsyXR-Quest.apk` is 72,686,848 bytes.
- APK inspection: application `world.rke.tipsyxr`, version `0.1.0` / code `1`, `arm64-v8a`, minimum API 32, target API 36, VR head-tracking feature present.
- APK SHA-256 `54A73CF5442AF475EFA8FC70D507898913D0BE2CDA5D7AAB890A0E55E5CB40EB`.
- Upstream preservation: all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc` unchanged; separate original checkout remains clean.

No headset was connected. On-device immersive rendering, passthrough composition, controller mappings, resume/tracking behavior, physical reach and sustained performance remain unverified. This is the first playable port, with the remaining campaign and tool systems listed in the [migration guide](../../TIPSYXR.md).

The ignored `Builds/` directory contains the local APK and runtime preview. Recreate these with the commands in the guide; no build caches or machine-specific performance-test metadata are committed.
