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
