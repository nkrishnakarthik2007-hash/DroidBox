# DroidBox runtime smoke test

## Purpose

This APK is a small, self-authored test app for checking whether an Android compatibility runtime can execute a real APK on Windows. It is not a benchmark and passing it does not establish broad Android compatibility.

Package: `com.nkk.droidbox.smoketest`

The app checks:
- Activity launch and visible UI
- Button/touch input
- SharedPreferences persistence after closing and reopening
- App-private file write/read

It requests no internet permission and does not access external storage.

## Build artifact

The APK is built by GitHub Actions from the repository source.

- Workflow run: https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/45319538426
- Artifact name: `droidbox-smoke-test-apk`
- Artifact retention: 30 days
- APK SHA-256 for this build: `d8efe9bc6139e977f913d45e463c614e8959d8d51da1db23914d5b5fac1b84be`

Download the artifact ZIP from the workflow run's Artifacts section and extract `app-debug.apk`.

## Test procedure (Windows)

1. Download a Windows build of the selected runtime from its official release page. Use only a trusted release.
2. Open DroidBox and select the runtime executable.
3. Select `app-debug.apk`.
4. Read the safety warning. This test APK is self-authored, but the runtime does not yet provide a verified security sandbox.
5. Launch the APK.
6. Record whether a window appears, whether text is readable, and whether the buttons respond.
7. Tap the persistence test button, close the app, relaunch it, and check whether the saved value remains.
8. Run the private-file test and verify the app reports that its own file was written and read.
9. Record runtime version, Windows version, result, visible errors, and approximate memory use.

## Result recording

Use these separate outcomes:
- **Pass:** the individual behavior worked as expected.
- **Fail:** the runtime started but the behavior failed or crashed.
- **Not tested:** no result is available.
- **Blocked:** runtime could not start because of a setup or platform issue.

Do not describe the runtime as Windows-compatible based only on a successful CI build. Native Windows display, input, audio, and app compatibility must be tested on a real Windows machine.

## Current CI status — 2026-12-02

The latest source revision's APK build passed:
- Workflow: [Build DroidBox smoke-test APK, run 46867557409](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46867557409)
- Artifact name: `droidbox-smoke-test-apk-ac4bca0056a0728ebaad5d72eac04d2545ea26cb`
- The artifact is retained for 30 days.

The integrated Windows runtime smoke test also passed in [installer workflow run 46865912328](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46865912328). The workflow required and observed these log signals:
- EGL initialization and Android Activity `onResume`
- Guest UI parsing
- JNI varargs regression probe
- Automatic private-file write/read round-trip
- Automatic SharedPreferences write/read round-trip
- Programmatic dispatch of the actual button click listener, followed by verification that the incremented count was committed and read back from SharedPreferences
- WebView local HTML document title and body markers, inspected through JavaScript

### What this does and does not prove

- **CI PASS:** the above startup, storage, preferences and WebView checks passed on a hosted Windows runner.
- **UI controls present, not automated:** the APK includes a button counter and private-file test button, but CI does not synthesize a mouse/touch tap to prove those controls respond.
- **Persistence across process restart: NOT TESTED:** SharedPreferences is checked within the current process; the workflow does not close and relaunch the app to verify persistence.
- **Real-device behavior: NOT TESTED:** the user's Windows 11 laptop, original crash-reproducing APK, actual app compatibility, audio, sustained stability, and RAM/CPU usage still require local testing.
- **Physical touch input: NOT TESTED:** the new button check calls Android `performClick()` to exercise the listener; it does not simulate a real mouse/touch event.
- **Process-restart persistence: NOT TESTED:** the count is committed and read back in the same process. A separate process relaunch test is still needed.

- **Historical failure:** an earlier Stubuika attempt produced a black window and font/text-shaping warnings. That older result belongs to a different runtime build and is not the result of the current CI smoke test.

A passing smoke test is evidence for these specific checks only. It is not proof of broad Android compatibility or a verified security sandbox.
