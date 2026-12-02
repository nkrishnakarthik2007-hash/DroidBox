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
