# NKK Runtime platform target and automatic updates

- **Product:** NKK Runtime
- **Owner/maintainer:** NKK project
- **Initial Android platform target:** Android 17 (API level 37), with compatibility work for older Android releases.
- **Policy:** Track the latest stable Android platform release. Do not silently jump to preview/beta platform builds in stable releases.

## Important distinction

NKK Runtime is the Android compatibility engine, not simply an Android version label. Updating its version string does not add Android framework APIs. Each platform upgrade must include the relevant framework/API behaviour, resources, graphics/input changes, permissions, storage behaviour, and compatibility tests.

The current runtime baseline is a research starting point. It is **not yet a complete Android 17 implementation**. Android 17 is the first platform target for the NKK-owned compatibility roadmap; support must be reported feature-by-feature and app-by-app until the required Android platform surface is implemented and tested.

## Actual bundled baseline (verified from packaging workflow)

The current packaging workflow still bundles **Android 12 / API 31 framework resources** from Google SDK Platform 31. The existing Lunaria runtime and those resources do not amount to complete Android 12 support, and they do not provide Android 17 support. The Windows About window now reads the packaged `runtime-info.json` metadata so users can see the platform resource version actually shipped.

Android 17 / API 37 remains the NKK development target. Moving from API 31 resources to API 37 requires obtaining and verifying the matching official platform resources, checking runtime resource-loading behaviour, implementing missing framework/API behaviour, and running compatibility tests. A metadata change alone is not an upgrade.

## Update channels

1. **NKK Runtime engine updates** — NKK-built runtime binaries, compatibility fixes, native libraries and runtime resources.
2. **Android platform compatibility updates** — NKK-maintained framework/API compatibility data and implementations that bring the engine towards the latest stable Android release.
3. **DroidBox application updates** — the Windows launcher and UI. This can update independently of the runtime.
4. **APK updates** — user-installed Android apps. Never update or replace these automatically without the user's choice.

## Automatic update design

- The runtime checks the NKK-owned update manifest on startup and periodically while DroidBox is running.
- The manifest identifies the latest **stable** runtime release, supported Windows architecture, minimum launcher version, Android platform target/API level, release notes, package URL, package size and SHA-256 digest.
- Use signed release metadata/packages; verify the signature and digest before installation. HTTPS alone is not the trust mechanism.
- Download updates in the background, support resume/retry, and avoid downloading when the user is on a metered connection unless they opt in.
- Stage updates separately from the active runtime. Close runtime processes cleanly, atomically switch versions, then run a startup health check.
- Keep the previous known-good runtime for rollback if startup or health checks fail.
- Never overwrite APKs, user data, app-private storage, settings, or saved runtime state during an engine update.
- Provide settings for automatic updates, stable channel, update notifications, and manual check. Stable is the default; preview builds require explicit opt-in.
- If no network is available, keep the installed runtime usable and retry later. Do not block launching an already-installed app just because the update server is unreachable.
- Do not install an Android platform upgrade that drops required compatibility without a tested migration path. Keep release notes and a visible version/API label.

## First automatic runtime updater implementation

The Windows app now contains a first implementation of a separate NKK Runtime updater:

- Checks the latest stable GitHub release at startup and every six hours while DroidBox remains open; the manual update button checks both the launcher and runtime.
- Looks for the separate `NKKRuntime-win-x64.zip` and `NKKRuntime-win-x64.sha256` release assets. Launcher-only historical releases are ignored.
- Downloads the package in the background, verifies its SHA-256 against the accompanying checksum asset, checks archive size and contents, and confirms the runtime version matches the release tag.
- Installs into `%LOCALAPPDATA%\\NKK\\NKKRuntime\\versions\\<version>` and changes `current.json` only after validation. Existing runtime versions remain side-by-side.
- The app uses the selected installed runtime for subsequent launches. APKs, app-private data, settings and runtime data are not part of the update package and are not intentionally modified.
- If the network is unavailable or no runtime asset exists, the current runtime remains available.

**Security limitation:** the initial checksum is distributed as a separate asset from the same GitHub Release. It detects accidental corruption and mismatched downloads, but it is not an independent publisher signature. Before calling this production-secure, add a public-key signature over the release manifest/package and verify it using a public key embedded in the app. This first updater is a prototype and must pass the release tests below before general distribution.

## Release gates

A stable NKK Runtime update must pass:
- Windows x64 build and package integrity checks.
- Runtime startup and clean shutdown.
- APK install/launch and Activity lifecycle smoke tests.
- Android API compatibility tests for the features changed in that release.
- Graphics/compositor and input tests.
- Private file storage and SharedPreferences persistence tests.
- Upgrade-in-place, data preservation, failed-update rollback and offline-start tests.
- Licence and third-party notice audit.

## Current verified baseline

The Windows CI smoke test on 2026-12-01 passed for the small NKK test APK. It confirmed EGL initialization, Activity onResume, a non-black composed frame, private-storage round-trip, and SharedPreferences round-trip. This is a narrow runtime smoke test, **not Android 17 certification or general APK compatibility**.

## Product promise

Describe support using tested Android API levels and tested app/features. Do not claim “latest Android supported” until the Android 17 compatibility suite passes. Keep the Android platform target current through planned, tested NKK releases rather than downloading arbitrary framework binaries at runtime.
