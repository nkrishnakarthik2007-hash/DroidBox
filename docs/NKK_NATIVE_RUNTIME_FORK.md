# NKK DroidBox native runtime fork

## Objective

Build and maintain an NKK-owned Android compatibility runtime for Windows 11.
Lunaria is the initial research baseline, not a permanent black-box dependency.
The DroidBox WPF shell remains a separate Windows-native product layer.

## Pinned upstream baseline

- Project: [yui0/lunaria](https://github.com/yui0/lunaria)
- Baseline release: `2026.11.24`, with subsequent upstream Windows fixes included
- Exact upstream commit: `1d538e7e0ddab3074131cfbce6f9d0825764316e`
- Main license: Mozilla Public License 2.0 (MPL-2.0)
- Nested source dependency: `Berry-OS/luna-ui`, pinned by upstream at `47b5df45b9973197227baa983efe7f261646d1d0`.
- Checkout must use recursive submodules. Other bundled third-party components have their own notices/licenses; retain and audit them before redistribution.

The source is tracked at `runtime/lunaria` as a pinned Git submodule for this bootstrap step. This is deliberately **not yet a vendored source copy**. It gives us a reproducible baseline while we prepare a complete source import that preserves file history, license notices, and nested dependency pins. Do not remove upstream notices or imply that NKK owns the original Lunaria contributions.

## Crash dump diagnosis and regression verification

The user's 5.09 GB Windows dump was inspected. The exception is `0xC0000005` (read access violation) in `lunaria.exe` at RVA `0x22EDB8`. The faulting instruction reads through an invalid pointer, `0x000000B000000030`.

The instruction and register state match Lunaria's `android_log_write()` JNI varargs path. The old SysV x86-64 layout places `gp_offset=0x30` and `fp_offset=0xB0` in a structure; Windows x64 treats `va_list` as a pointer. Those fields were therefore interpreted as the bogus pointer seen in the dump. Upstream commit `1d538e7e0ddab3074131cfbce6f9d0825764316e` includes Windows x64 pointer-style varargs handling.

### Windows CI verification — 2026-11-28

Draft PR #11 integrates the source-built runtime into the Windows packaging job. GitHub Actions run [46169330499](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46169330499) completed successfully.

The retained smoke-test artifact was inspected, not just the job conclusion:

- The runtime emitted the exact `[java D/DroidBoxSmokeTest] JNI varargs regression probe` log line.
- ANGLE D3D11 EGL initialized successfully.
- The NKK smoke-test Activity reached `onResume`; the guest UI parsed without a missing-framework-resource warning.
- Three compositor frames were captured. The final 576×749 frame was non-black and visibly displayed the DroidBox Android Runtime Test UI.
- The smoke-test process remained active for the required 8-second observation window and was then stopped by the test harness.

This proves that the source-built runtime passed this specific Windows CI smoke APK and rendered a visible frame on the hosted Windows runner. It does **not** prove that the user's original failing APK works, that the runtime is compatible with arbitrary APKs, or that the same result has been reproduced on the user's physical Windows 11 laptop.

## Source-build CI

Workflow: `.github/workflows/build-nkk-lunaria-windows.yml`

- Runs on pull requests and pushes to `main` when the runtime pin, source-build workflow, release workflow, or runtime documentation changes; it can also be started manually.
- Checks out Lunaria and its nested `luna-ui` source recursively.
- Uses the upstream documented Linux-to-Windows UCRT cross-build path (`make dist-cross-win`).
- Pins the llvm-mingw UCRT toolchain version used by the upstream release helper.
- Builds with debug information and uploads the ZIP, checksum and build log as a 14-day Actions artifact.
- The source build and integrated packaging/smoke job passed on 2026-11-28. The packaging workflow consumes the matching source-build artifact and verifies its checksum.

Upstream's own documentation says Windows packages can be produced with `make dist` under MSYS2 UCRT64 or `make dist-cross-win` from Linux. Its published native Windows display/audio status remains experimental, so a successful compile is not an app-compatibility pass.

## Android platform target and update policy

NKK Runtime's initial latest-platform target is **Android 17 (API level 37)**. The project must track the latest stable Android release over time, while retaining compatibility with older Android APIs where feasible. This is a target, not a claim that the current Lunaria-based baseline already implements Android 17.

See [NKK Runtime platform target and automatic updates](NKK_RUNTIME_VERSIONING_AND_UPDATES.md) for the required separate update channels, signed update manifest, background download, staged installation, health checks, rollback, and user-data preservation.

## Product requirements

### Windows shell and launcher

- Keep the launcher a native WPF Windows 11 application.
- Use proper Windows title-bar behavior: drag/move, resize, snap layouts, minimize, maximize/restore, and close.
- Preserve keyboard accessibility, DPI scaling, system theme integration, and standard window behavior.
- Give the launcher a polished app-library experience: real APK icons/names, search, add/import, launch, app details, settings, diagnostics, and clear empty/loading/error states.
- Android apps should appear in their own resizable windows where the runtime architecture permits it.
- Keep the launcher independent of the runtime backend so runtime experiments cannot break the library UI.

### Runtime engineering

- Build the native runtime from source in CI for Windows x64.
- Keep a debug-symbol build and upload symbols/dumps as workflow artifacts where possible.
- Add a repeatable smoke test for package extraction, Activity startup, rendering, input, file persistence, and clean shutdown.
- Capture native crash dumps on test failures; do not silently change machine-wide registry settings.
- Track compatibility by tested app/device/API/ABI and observed stage. Never claim universal APK support.
- Do not execute untrusted APKs; this experimental runtime is not a security sandbox.

## Phased implementation

1. **Source baseline:** pinned Lunaria and nested submodule versions; licence notices retained.
2. **Reproducible Windows build:** source build and checksum artifact verified in CI.
3. **Crash reproduction:** dump diagnosis identified the Windows x64 JNI varargs ABI mismatch.
4. **Regression:** the source-built runtime passes the NKK JNI varargs smoke probe and renders a visible frame in hosted Windows CI.
5. **Actual laptop verification:** still pending; rerun the original failing APK on the user's Windows 11 laptop and capture the result before promoting the runtime.
6. **Runtime fork:** move the source into an NKK-maintained source tree (or NKK-owned upstream fork) while preserving MPL-2.0 notices and third-party licence files.
7. **Compatibility expansion:** test input, persistence, graphics, audio, ARM32/ARM64 and representative open-source APKs.
8. **Release gate:** no stable runtime release until the actual laptop reproducer and supported test set pass.

## Build notes

Upstream documents Windows builds using MSYS2 UCRT64, Android SDK/NDK, CMake, Ninja, GCC, GLFW, ANGLE, Boost, OpenSSL, zlib and Vulkan headers. A Linux cross-build is also documented. The source tree contains a nested `src/luna-ui` submodule, so recursive checkout is required.
