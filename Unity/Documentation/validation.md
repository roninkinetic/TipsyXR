# First playable validation

Validated on December 4, 2026 with Unity **6000.5.10f1**.

- Unity script compilation: passed.
- EditMode suite: **22 passed, 0 failed, 0 skipped** (drink rules, composition, hand ownership, serving/payout, pour acceptance, placement/reset and mode fallback).
- Desktop runtime: initialized and rendered for visual inspection. The screenshot is a desktop preview, not headset evidence.
- Android development build: **succeeded**, `TipsyXR-Quest.apk`, 52,257,588 bytes.
- APK inspection: application `world.rke.tipsyxr`, version `0.1.0` / code `1`, `arm64-v8a`, minimum API 32, target API 36, VR head-tracking feature present.
- APK SHA-256: `D13F9D1541541F8C48376E20A6821F737F8EB80CCEC1EBF372DDC0E2E9A1B4F4`.
- Upstream preservation: all files inherited from `c2a7cf213cbc944cd9b19c0ea2f0d85ccf3927cc` unchanged; separate original checkout remains clean.

No headset was connected. On-device immersive rendering, passthrough composition, controller mappings, resume/tracking behavior, physical reach and sustained performance remain unverified. This is the first playable port, with the remaining campaign and tool systems listed in the [migration guide](../../TIPSYXR.md).

The ignored `Builds/` directory contains the local APK and runtime preview. Recreate these with the commands in the guide; no build caches or machine-specific performance-test metadata are committed.
