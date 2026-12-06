# DroidBox — Engineering Handoff

Review date: 2026-11-29

## Repository and release

- Repository: https://github.com/nkrishnakarthik2007-hash/DroidBox
- Default branch: `main`; latest main commit observed: `bb2dd19cfdf48e56526b54374ea54bb19625b16e`.
- Latest published stable release observed: `v0.1.112` (2026-11-28). The release contains Windows install/update assets. No release was published from the current draft runtime PR.
- Main-branch Windows shell build and release workflow for v0.1.112 passed.

## Current runtime work

- Draft PR #11: https://github.com/nkrishnakarthik2007-hash/DroidBox/pull/11
- Branch: `feature/nkk-native-runtime-fork`
- Pins Lunaria at `1d538e7e0ddab3074131cfbce6f9d0825764316e`, recursively pins its nested UI dependency, builds from source, verifies the package checksum and integrates the resulting Windows runtime into DroidBox packaging.
- The user's crash dump identifies a Windows x64 JNI varargs ABI mismatch in `android_log_write()`. The upstream pinned commit contains the matching Windows fix.
- PR workflow run #131 / [run 46169330499](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46169330499) passed the Windows release/package job.
- The uploaded smoke artifact was downloaded and inspected: JNI varargs probe present, ANGLE/EGL initialized, Android Activity reached `onResume`, guest UI parsed, and a non-black 576×749 compositor frame showed the NKK smoke-test UI.
- This is hosted Windows CI evidence only. The original failing APK has not yet been retested on the user's physical Windows 11 laptop. The current source-build and packaging checks are tracked on PR #11; always check the PR's latest status before relying on a new head. Earlier run 46169330499 passed and its smoke artifact was inspected. Do not call the runtime stable or universally compatible.

## Feedback and diagnostics

- A static public feedback page already exists at `feedback/index.html`; it opens a prefilled public GitHub issue after the user continues.
- Current page has category, version, Windows version, experience and description, but lacks a reproduction-steps field and an explicit acknowledgement that the resulting issue is public.
- Draft PR #12 adds reproduction steps and an explicit acknowledgement before opening a public issue. Its feedback validation, Python inspector tests and packaging workflow passed. No diagnostics are silently uploaded by the page.
- Runtime logs remain local until the user explicitly creates and shares a sanitized bundle.

## Deployment and release

- The current stable v0.1.112 remains the published build. PR #11 is not merged and has not been released.
- No production deployment or stable release was performed during this review.
- The next runtime release gate is the original crash reproducer on the user's Windows 11 machine, followed by compatibility checks for input, persistence, audio and ARM ABIs.

## Exact next steps

1. Review PR #11 and its CI artifact evidence.
2. On the user's Windows 11 laptop, install a PR build only after explicitly choosing to test it; run the original failing APK and capture logs/result.
3. Keep the current stable release unchanged until that test passes.
4. Review the separate feedback-page PR when opened.
5. Continue the compatibility matrix; do not treat a smoke APK as general Android compatibility.

## Daily review — 2026-11-30

### Latest verification
- Main's latest observed commit is `bb2dd19cfdf48e56526b54374ea54bb19625b16e` (2026-11-28).
- Latest stable release remains [v0.1.112](https://github.com/nkrishnakarthik2007-hash/DroidBox/releases/tag/v0.1.112). No new release was published.
- PR #11 current-head revalidation is now complete: source-build run [46177497040](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46177497040), packaging run [46177497024](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46177497024), smoke-APK run [46177497098](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46177497098), and Windows/Ubuntu tests [46177497042](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46177497042) all completed successfully.
- The earlier integrated smoke artifact [46169330499](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46169330499) was inspected and showed a non-black guest UI frame after Android Activity `onResume`. The latest smoke run's artifact was not re-downloaded and inspected during this review.
- PR #12 feedback validation [46176966376](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46176966376) passed. It adds reproduction steps and a public-issue acknowledgement; the form does not upload diagnostics or APKs.
- The PR-branch README now identifies v0.1.112; the default-branch README still says v0.1.93 until the runtime PR is merged.
- Live GitHub Pages response was not verifiable from this environment. No physical-device test was performed.

### Exact next steps
1. Review PR #11 now that all current-head jobs pass; keep it unmerged until the original crash APK is tested on the user's Windows 11 laptop.
2. Review PR #12 separately.
3. Inspect the latest smoke artifact, then test input, persistence, audio, native ABIs and representative APKs.
4. Keep v0.1.112 as the stable release until physical-device results justify a new release.
5. Do not describe the runtime as generally compatible or sandboxed.

### Current documentation commit validation — head `4ad1ac1672490076c47026380738330c51c93cf4`
- Python inspector tests [46296516471](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46296516471) passed on Windows and Ubuntu.
- Smoke-test APK build [46296516562](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46296516562) passed.
- Source runtime build [46296516486](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46296516486) and packaged release/smoke workflow [46296516414](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/46296516414) were still running at the time of this handoff update. Recheck them before relying on the latest head.

## Modern dashboard integration validation

The modern Windows dashboard and About window are integrated with the native Windows runtime source-build branch in pull request #15. Windows shell compilation is passing; the full runtime packaging and native smoke-test workflows remain required before release.


## Daily update — 2026-12-06

### UI and app discovery work on `feature/nkk-native-runtime-fork`
- Ported the newer WSA-inspired sidebar dashboard and About page onto the runtime branch.
- Replaced the radial glow/blur and translucent glass-like surfaces with opaque dark panels; disabled the Windows Mica backdrop. The title bar remains native and resizable.
- Added a dedicated Settings window for the runtime executable, persistent app-data folder, package cache and runtime configuration file. Folder/config actions are user-triggered.
- Added a Discover apps entry that opens Lunaria's own graphical app-discovery launcher with the same persistent data root and cache used by DroidBox app launches.
- Added visible and documented acknowledgement: “Built with help from Project Lunaria”; retained MPL-2.0 attribution and upstream notices.
- The Amazon Appstore Windows integration is discontinued; DroidBox does not claim to provide it. Lunaria's current built-in discovery is APKPure-based; users should verify package IDs and publishers.

### Validation and release gate
- Static source checks confirmed every MainWindow and AboutWindow XAML event handler has a matching method; the opaque MainWindow XAML has no 8-digit alpha colors or BlurEffect, and the Mica backdrop call is removed.
- A full .NET/WPF build and GitHub Actions run have not yet been verified for this latest head. The PR remains draft; do not merge or publish a release based only on static checks.
- The runtime remains the pinned Project Lunaria source build. The previously diagnosed Windows x64 JNI varargs crash fix is present in the pinned upstream commit and passed the earlier hosted CI smoke test; the original failing APK still needs testing on the user's physical Windows 11 laptop.
- Stable release remains v0.1.112 until the physical-device crash reproducer and compatibility gates pass.


## Follow-up — 2026-12-06: connect app discovery to the library

- Added a lightweight WPF dispatcher monitor for Lunaria's `downloads` directory under the shared package cache.
- The monitor imports completed APK/XAPK/APKM/APKS/AAB files into the normal DroidBox library; it waits until the file can be opened exclusively so partially downloaded files are not copied.
- No package is automatically executed. Users still choose an app and launch it through the existing runtime/security warning flow.
- Commit: `567078898d2b49a643dcec5c573a9058b9f17dc7`.
- New CI runs triggered on this commit: smoke APK #47656256226, Windows shell #47656256301, Lunaria source build #47656256289, full installer/runtime smoke #47656256258. These were queued/pending at the time of this update.
- Earlier source-build and installer workflows for commit `b490648b1efdee5bce670d7a487ed11e37687fea` were still reported in progress; they had not produced artifacts or final smoke results. Do not treat the preview as ready until the new runs complete.


## Current engineering checkpoint — 2026-12-06 (authoritative latest update)

- Current branch: `feature/nkk-native-runtime-fork`; PR #11 remains open and draft.
- Latest fully validated CI head: `f821d0bd83b66be1f9036d91002d0bedc6b745b8`. Windows shell, Lunaria Windows x64 source build, smoke APK build, and integrated installer/native Windows smoke all passed: [shell](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47659046600), [runtime](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47659046543), [smoke APK](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47659046541), [installer + native smoke](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47659046538).
- The installer preview artifact was uploaded by run 47659046538. The public-release step was skipped because this is a feature branch.
- Commit `f821d0b` registers the discovery process before start, prevents duplicate discovery windows, stops the monitor when discovery exits, and terminates the discovery process tree when the dashboard closes.
- Follow-up commit `e748885` cleans up the discovery process and timer if startup or monitor initialization throws after process creation. README commit `62209d5` corrects the opaque-surface description, lists AAB intake, and updates current build status.
- The follow-up commits `e748885` and `62209d5` have not yet been validated by CI. Check the latest branch-head workflows before relying on them.
- Hosted CI is not a substitute for testing on the physical Windows 11 laptop. The original crash-reproducing APK, real user APKs, input, audio, persistence, ABI coverage and security review remain release gates.
- Stable release remains v0.1.112. Do not merge PR #11 or publish a release until the physical-device and compatibility gates are satisfied.


## Current engineering checkpoint — 2026-12-06 (latest head)

- Current branch: `feature/nkk-native-runtime-fork`; PR #11 remains open and draft. Current head: `7ba40454d931fd8d8e6ec93f151470a6d42242a3`.
- Smoke-test APK build [47667206776](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667206776) passed.
- Windows x64 UCRT source build [47667206794](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667206794) was still running at the latest check, compiling the pinned Lunaria source.
- Integrated installer and native Windows smoke [47667206953](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667206953) was still running at the latest check. WPF build, self-contained publish and APK inspector bundling passed; runtime bundling was in progress. Recheck both workflows before describing this head as fully validated.
- Earlier code head `e44620e451ebaa55a453b3a3553cf4c2e9fb4786` passed Windows shell build, source-built runtime, integrated installer packaging and native smoke. Its controlled smoke test exercised the JNI varargs probe, initialized ANGLE/EGL, reached Activity `onResume`, parsed guest UI and captured a non-black compositor frame.
- The launcher now discovers installed Edge/Chrome for the optional Windows WebView bridge, respects an explicit `LUNARIA_WEB_BROWSER` override and logs the selected executable. This is path discovery only; physical WebView/CDP behavior still requires Windows 11 testing.
- Runtime preflight checks for Android framework `resources.arsc` rather than hard-coding compiler-specific DLL names. Packaging resolves the runtime's PE import closure.
- The in-app updater targets stable GitHub releases; development-branch preview artifacts are not offered by that stable update channel. Existing stable installations need a separately approved stable release before receiving the new runtime.
- AndroidX SplashScreen compatibility remains unresolved. The pinned runtime declares SplashScreen classes but its Activity framework-gap registration does not currently provide a functional `Activity.getSplashScreen()` handoff. Do not add a no-op stub; obtain the original APK stack trace and implement the required platform behavior.
- Hosted CI does not replace physical Windows 11 testing. The original Sai Sathwika APK, SplashScreen path, real WebView behavior, input, audio, persistence, ABI coverage and security review remain release gates.
- Stable release remains v0.1.112. Do not merge PR #11 or publish a release without explicit approval and completion of the physical-device and compatibility gates.


## Engineering checkpoint — 2026-12-06 (head 69f2b06)

- Branch: `feature/nkk-native-runtime-fork`; PR #11 remains open and draft. This checkpoint records commit `69f2b06eba58744ce5f8cc91b3bd897389d08a7f`.
- Smoke-test APK workflow [47667595031](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667595031) passed.
- Windows x64 UCRT source build [47667594838](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667594838) remains in progress at the latest check; checkout, pinned source verification, prerequisites and compiler setup passed, while native source compilation is still running.
- Installer workflow [47667594883](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47667594883) remains in progress at the latest check. WPF build, self-contained publish and APK inspector startup check passed; runtime bundling is waiting for the matching source-build artifact. Native Windows smoke test and installer packaging have not yet run for this head.
- A second status check confirmed those two jobs were still running; do not infer a timeout or success without a completed workflow result.
- The in-app updater remains on the stable GitHub release channel. Feature-branch preview builds are not distributed to existing stable installations.
- SplashScreen investigation was rechecked against the pinned upstream repository `yui0/lunaria` at `1d538e7e0ddab3074131cfbce6f9d0825764316e`: `platform_classes.h` lists the SplashScreen class names, but `rt_gap_activity2` in `dvm_framework_gaps.h` only registers `finishAffinity()` and `setTitle(I)`; `dvm_runtime.c` registers that gap table for `Landroid/app/Activity;`. This confirms the class-name list alone does not implement the Activity API handoff. No no-op stub was added.
- Remaining release gates: successful source build and native smoke on this head; physical Windows 11 testing; original Sai Sathwika APK including AndroidX SplashScreen; real WebView/CDP, input, audio, persistence, ABI coverage and security review.
- Stable release remains v0.1.112. Do not merge PR #11 or publish a stable release without explicit approval and completion of the release gates.
