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

1. **Windows shell:** WPF application, NKK branding, app library, APK import, search, app details, settings, diagnostics, updates.
2. **APK inspection:** bounded metadata inspection before launch; selecting an APK must not execute its code.
3. **Runtime supervisor:** start/stop the selected runtime, capture logs, explain failures, and keep the Windows shell responsive.
4. **Android compatibility runtime:** current source-built runtime baseline, with compatibility gaps fixed based on reproducible APK tests.
5. **App presentation:** prefer individual resizable Windows-style app windows where the current runtime architecture supports them. Do not claim this is complete until it is implemented and tested.

## Performance and compatibility rules

- Do not promise a 60x reduction in storage or RAM. Measure installed size, idle memory, per-app memory, CPU use, startup time, and shutdown behavior on representative hardware.
- Avoid shipping a full Android launcher, settings desktop, and unrelated system apps when they are not required by the selected runtime.
- Retain Android framework/runtime components that are actually required by supported APKs. Removing required components can break apps.
- Track compatibility per APK, Android API level, ABI, and tested feature. A successful test APK is not proof that all APKs work.
- Keep real-app regression tests for the known SaiSathwika WebView issue and Hunter Assassin native crash.
- Never describe the experimental runtime as a security sandbox. Only run APKs the user trusts.

## Current evidence and release gate

The December 2, 2026 PR #17 head has successful GitHub checks for the Windows x64 source build, runtime/package release workflow, Windows shell build, and Python inspector tests on Windows and Ubuntu.

The automated smoke test previously reached Android Activity `onResume()`, initialized EGL, and rendered a non-black frame. This is useful evidence for that specific test APK only. It does not prove the two known real-app regressions are fixed on the user's laptop.

Keep PR #17 as a draft until the real-app regression tests and final package review are complete. Do not publish a stable release based only on CI compilation or the small smoke APK.

## Immediate engineering priorities

1. Keep the PR #17 Windows shell and source-built runtime as the integration baseline.
2. Verify the exact packaged installer contents and visible product branding.
3. Re-run the smoke APK and inspect the resulting frame and logs.
4. Re-test SaiSathwika (WebView) and Hunter Assassin (native crash) on a Windows 11 machine.
5. Fix input, persistence, audio, ABI, and app-window behavior based on observed failures.
6. Measure runtime footprint before making lightweight-performance claims.
