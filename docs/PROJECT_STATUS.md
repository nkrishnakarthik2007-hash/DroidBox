# Current handoff — 2026-12-07

This section supersedes older dated handoff notes below where their branch, PR, build or release status differs.

## Active development
- Repository: https://github.com/nkrishnakarthik2007-hash/DroidBox
- Active branch: `feature/nkk-saas-product-foundation-clean`
- Draft PR #19: https://github.com/nkrishnakarthik2007-hash/DroidBox/pull/19
- Verified head: `df1a65e06903f33614e83049dcc1f9637e17127c`
- PR remains open and draft. It is not merged; the default branch and published stable release were not changed by this PR run.

## Latest CI evidence
Workflow run [47758629010](https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47758629010) completed successfully on the verified head:
- WPF shell build and tests passed.
- Source-built Windows x64 Lunaria runtime passed build and package verification after the DroidBox branding patch.
- Native Windows runtime smoke test passed basic EGL startup/rendering, Activity `onResume`, guest UI parsing and non-black frame capture.
- Velopack packaging passed.
- Silent installer installation passed; CI discovered and verified the Velopack launcher, updater, app payload, version metadata and Lunaria runtime.
- Silent uninstallation passed and the test verified that the application/updater files were removed.
- Separate Python inspector tests, web console checks and Android smoke-test APK build also passed on this head.

Artifacts from this CI run:
- Installer preview: https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47758629010/artifacts/16032209657
- Installer lifecycle report: https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47758629010/artifacts/16033940318
- Native runtime smoke report: https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/runs/47758629010/artifacts/16033022663

The PR workflow skipped the GitHub Release publishing step. The installer is an unsigned CI preview, not a stable release, and has not yet been installed on the user's physical Windows 11 laptop. A passing smoke test proves only basic startup/rendering; it does not prove broad app compatibility, input, storage, audio, or sandboxing.

## Immediate next work
1. Keep PR #19 draft and do not merge/publish without explicit instruction.
2. Test the CI installer on the user's Dell Windows 11 laptop only when the user chooses to do so; verify first launch, app library, runtime launch and update behaviour.
3. Continue the product UX work with an explicit first-run/setup experience and clear runtime/compatibility status.
4. Complete live Supabase Auth/device/sync acceptance only after redirect and email-delivery configuration.
5. Preserve the local-first boundary and Project Lunaria MPL-2.0 notices/attribution.

---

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
