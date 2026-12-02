# NKK DroidBox — Product and Runtime Direction

Decision date: 2026-12-02
Status: active product direction

## Product goal

NKK DroidBox is a Windows desktop application for installing, organizing, inspecting, and launching supported Android APKs. The user should work from the NKK DroidBox Windows interface, not from a full Android desktop.

## Approved runtime approach

- Continue the existing Windows-native runtime integration already developed in this repository.
- The current runtime baseline may use Project Lunaria. Reusing it is acceptable; replacing it merely to avoid its name is not a product requirement.
- Build and package the runtime reproducibly from pinned source where the existing pipeline supports it.
- Present the product to users as **NKK DroidBox** and **NKK DroidBox Runtime** in the Windows UI, installer, shortcuts, splash screen, settings, and diagnostics.
- Preserve upstream attribution, licence texts, notices, and any required third-party names in legal/technical acknowledgements. Branding the product as NKK DroidBox does not mean claiming authorship of upstream code.
- Do not introduce an Android Emulator/QEMU/AVD or full Android system-image dependency as the default runtime path. The product does not need a full Android desktop.
- Do not build a second independent runtime architecture in parallel unless a measured blocker justifies it.

## Product architecture

The pinned upstream runtime documentation at commit `1d538e7e0ddab3074131cfbce6f9d0825764316e` describes an app-focused compatibility layer, not a full Android system image:

- It loads the Android application's own APK and executes ARM32/ARM64 native code through Dynarmic.
- It includes a Dalvik interpreter for the APK's `classes*.dex` files.
- It bridges selected Android interfaces and services, including JNI, EGL/OpenGL ES, MediaCodec, and other host integrations.
- It supports APK, APKM, XAPK, APKS, and AAB package intake; WebView content uses a Chromium-family browser or the bundled browser component.
- The upstream README describes a Windows x64 ZIP of about 35 MiB. That is an archive-size statement, **not** a measurement of RAM use or proof that every Android app works.

DroidBox's layers are:

1. **Windows shell:** WPF application, NKK branding, app library, APK import, search, app details, settings, diagnostics, updates.
2. **APK inspection:** bounded metadata inspection before launch; selecting an APK must not execute its code.
3. **Runtime supervisor:** start/stop the selected runtime, capture logs, explain failures, and keep the Windows shell responsive.
4. **Android compatibility runtime:** the pinned app-focused compatibility layer, with compatibility gaps fixed based on reproducible APK tests.
5. **App presentation:** the runtime currently presents its own application/game surface. Individual resizable Windows-style app windows are a future goal only if the engine can support them reliably; do not claim this is already implemented.

## Performance and compatibility rules

- Do not promise a 60x reduction in storage or RAM. Measure installed size, idle memory, per-app memory, CPU use, startup time, and shutdown behavior on representative hardware.
- Avoid shipping a full Android launcher, settings desktop, and unrelated system apps when they are not required by the selected runtime.
- Retain the runtime's required interpreters, native bridges, framework resources, and host services. This design is not a full Android OS, but it still needs substantial compatibility components; removing required pieces can break apps.
- Track compatibility per APK, Android API level, ABI, and tested feature. A successful test APK is not proof that all APKs work.
- Keep real-app regression tests for the known SaiSathwika WebView issue and Hunter Assassin native crash.
- Never describe the experimental runtime as a security sandbox. Only run APKs the user trusts.

## Current evidence and release gate

The December 2, 2026 PR #17 head has successful GitHub checks for the Windows x64 source build, runtime/package release workflow, Windows shell build, and Python inspector tests on Windows and Ubuntu.

The automated smoke test previously reached Android Activity `onResume()`, initialized EGL, and rendered a non-black frame. The upstream project README also documents a no-system-image architecture; this does not mean APKs run directly on Windows without an Android compatibility layer. This is useful evidence for that specific test APK only. It does not prove the two known real-app regressions are fixed on the user's laptop.

Keep PR #17 as a draft until the real-app regression tests and final package review are complete. Do not publish a stable release based only on CI compilation or the small smoke APK.

## Immediate engineering priorities

1. Keep the PR #17 Windows shell and source-built runtime as the integration baseline.
2. Verify the exact packaged installer contents and visible product branding.
3. Re-run the smoke APK and inspect the resulting frame and logs.
4. Re-test SaiSathwika (WebView) and Hunter Assassin (native crash) on a Windows 11 machine.
5. Fix input, persistence, audio, ABI, and app-window behavior based on observed failures.
6. Measure runtime footprint before making lightweight-performance claims.


## Real APK log findings (2026-11-30)

The previously captured Windows runtime logs provide a more precise checkpoint for the two real-app regressions. These are observations from one run each, not a claim of compatibility or a complete root-cause analysis.

### SaiSathwika (Capacitor / WebView)

- The app package is identified as `in.saisathwika.shop` and the ARM64 native libraries are prepared.
- The Activity reaches `onResume()`.
- In the older captured run, the runtime reports `no web engine (LUNARIA_WEB_ENGINE=auto)` and `net::ERR_NOT_IMPLEMENTED` for WebView. This points to WebView host discovery/bridge setup as the immediate observed blocker in that run.
- The current CI smoke test automatically creates a WebView and checks local HTML content, but that synthetic test does not prove this Capacitor application works end-to-end.

### Hunter Assassin (Cocos2d / ARM64 / OpenGL ES)

- The package is identified as `com.rubygames.assassin`, ABI `arm64-v8a`; the run loads `libAssassin.so` and enters the game's native initialization.
- The log records an unresolved Android UI constant, followed by a Java NullPointerException in `Cocos2dxActivity.hideVirtualButton()`.
- The log also records unimplemented `android.media.SoundPool` constructor/listener/autoResume methods.
- EGL 1.5 initializes, the renderer submits GL draw calls, and the runtime records `[boot] card down (guest presented its first frame)`.
- The same captured run then ends with Windows exit code `-1073741819` (`0xC0000005`, access violation). The available text log does not identify the native faulting instruction or module, so it does not prove whether the Java UI exception, missing SoundPool behavior, graphics bridge, or another native issue caused the access violation.
- Firebase TLS certificate failures and missing Google Play services are also logged. Treat these as separate compatibility/network findings unless a dump proves a causal link to the native crash.

### Required next diagnostic

Capture and inspect the per-user Windows Error Reporting minidump for the exact runtime executable after reproducing the Hunter Assassin exit. Keep the native debug symbols from the source build. Use the dump's exception address, faulting module, and native stack to identify the crash site before changing emulator/runtime code. Separately implement and test the missing Android API behaviors (UI flag and SoundPool) with focused regression tests. Do not label Hunter Assassin as fixed until the same APK reaches sustained rendering without an access violation.


## Runtime source audit: Hunter Assassin audio (2026-12-02)

A read-only audit of the exact pinned Lunaria source commit used by the build (1d538e7e0ddab3074131cfbce6f9d0825764316e) confirms:

- The runtime contains a Java AudioTrack implementation backed by its PCM output queue (src/dvm/dvm_runtime.c, around the android.media.AudioTrack implementation).
- The source registers android.media.SoundPool in its platform class-name inventory (src/dvm/platform_classes.h), but a search of the runtime implementation source finds no corresponding SoundPool method table or native implementation.
- This matches the earlier Hunter Assassin log, which reports unresolved SoundPool constructor/listener/autoResume calls. It is a concrete missing API implementation, not merely an audio-device configuration issue.
- The current View.setSystemUiVisibility() implementation stores the requested integer and notifies the listener, but the earlier Hunter Assassin log also reports an unresolved static Android UI flag. The exact field name/value needs to be captured from a fresh complete log before adding a constant; do not guess it.

Implementation order: first add a focused SoundPool API test APK that covers constructor, load, load-complete callback, play, pause, resume, stop, unload, and release. Then implement the minimal useful sample-playback path using the existing PCM mixer, with safe handling for sample IDs, stream IDs, loop count, volume, playback rate, and resource release. Do not return success for methods that silently do nothing. Run the focused test and Hunter Assassin regression before declaring the gap closed.
