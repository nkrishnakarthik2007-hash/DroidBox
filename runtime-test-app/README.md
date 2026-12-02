# DroidBox Smoke Test APK

A tiny, self-authored Android application used to test runtime fundamentals without user accounts, network access, or personal data.

## What it checks
- APK launch and Activity lifecycle.
- Basic Android UI rendering.
- Android button callback (programmatically triggered in CI; physical touch is not tested).
- SharedPreferences write/read in one launch.
- SharedPreferences marker verification after a separate runtime process relaunch (CI check being validated).
- App-private file write/read.

The app has no network permission and does not access external storage. Its expected behavior is intentionally simple so failures can be attributed to runtime compatibility rather than a large app framework.

**CI validation status:** the runtime smoke workflow now starts the APK twice with the same `--data-root`. The first launch writes a marker and exits; the second launch checks that the marker survived. Treat this as verified only when the workflow reports the `Two-process SharedPreferences persistence PASS` log signal. Physical touchscreen input is not tested; CI invokes the Android button callback programmatically.

## Build
The GitHub Actions workflow **Build DroidBox smoke-test APK** builds a debug APK and publishes it as the `droidbox-smoke-test-apk` workflow artifact.

Package: `com.nkk.droidbox.smoketest`
Minimum SDK: 23
Target SDK: 28 (kept modest for an initial compatibility baseline)
