# DroidBox product direction: lightweight apps and gaming

## Product promise

**NKK DroidBox — Android apps and games on Windows.**

DroidBox should feel like a polished Windows 11 desktop product: fast to open, visually distinctive, low on background activity, and honest about app compatibility.

## Runtime architecture: no full virtual machine by default

The product must not require users to boot a complete Android desktop or a heavyweight general-purpose virtual machine just to launch an app.

However, Android APKs depend on Android framework APIs, application lifecycle, system services, graphics, audio, input, and native libraries. A Windows launcher alone cannot execute arbitrary APKs. DroidBox therefore needs a compact Android compatibility/runtime layer. The goal is to host only the Android components required by the selected app, not to recreate a full Android device or desktop environment.

The current pinned Project Lunaria integration is experimental. It must be evaluated against real apps and games before making compatibility or performance claims. Keep the runtime modular so another lightweight engine can be evaluated later without rewriting the Windows shell.

## Design principles

- Keep the native Windows taskbar visible in normal maximized mode.
- Use a custom, tasteful Windows 11 / Fluent-inspired interface with a distinctive NKK identity.
- Use dark and light themes, restrained accent gradients, readable typography, and subtle motion.
- Avoid permanent blur layers, animated backgrounds, and unnecessary always-running processes.
- Keep the normal app library and gaming experience in one product, with distinct app and game views.
- Make every visible control functional; label experimental features honestly.
- Preserve app data, settings, imported packages, and user profiles across updates.

## Planned product areas

### Home
- Recently launched apps and games.
- Continue / launch actions.
- Quick access to app library, game library, store, and runtime health.
- Clear empty states with useful next actions.

### App library
- Import APK, XAPK, APKM, and APKS where supported.
- Search, sort, categories, favourites, app details, remove and launch.
- Keep original user-selected APK files safe; clearly explain managed copies.

### Gaming hub
- Game-specific profiles.
- Keyboard and mouse mapping editor, with draggable touch targets.
- WASD movement, tap, hold, repeated tap, swipe, aim and camera-look controls where the runtime can expose touch input.
- Shooting mode with mouse capture and configurable sensitivity.
- Optional crosshair overlay, disabled by default and with anti-cheat/game-policy warnings.
- Gamepad mapping for supported Windows controllers.
- Per-game resolution, orientation, frame-rate cap and graphics options only when the runtime exposes them.
- Screenshots and recording only when implemented and tested.
- Macros and multi-instance are later, opt-in features; do not make them core dependencies.

### Store
- Start with a catalogue of trusted, legally distributable open-source apps, such as F-Droid metadata.
- Provide publisher/developer links and source attribution.
- Use official download links or repository APIs under their terms.
- Verify package signatures/hashes where source metadata supports it.
- Show permissions, source, package ID, version and update status before install.
- Do not scrape, rehost, proxy, or redistribute proprietary store APKs without permission.
- Treat Google Play Services, Google Play Store, and Amazon Appstore as separate compatibility/licensing projects, not guaranteed features.

### Runtime and performance
- Single app/session first; do not start multiple Android instances automatically.
- Lazy-load runtime components and shut down idle processes.
- Provide transparent runtime status, bounded logs, and crash diagnostics.
- Measure startup time, memory, CPU, GPU, input latency and frame pacing on real Windows hardware.
- Avoid claiming low resource use until measured on representative PCs.

## Gaming input architecture

The keyboard mapper must be a real input bridge, not a decorative overlay. It needs:
1. A runtime API for pointer/touch injection and key events.
2. A coordinate transform from Windows client area to Android display coordinates.
3. Per-game control profiles stored outside the application install directory.
4. Focus handling, mouse capture/release, pause/escape behavior, and safe cleanup.
5. Tests for scaling, aspect ratios, rotation, multi-touch, and lost focus.

If the current runtime cannot inject the required events reliably, expose the feature as unavailable rather than simulating success.

## Compatibility and release gates

- A successful Windows build is not proof that Android apps run.
- A smoke-test APK is not proof that games work.
- Test at least one simple app, one app with native libraries, one game with touch controls, and one game with intensive graphics before promoting gaming support.
- Test on integrated graphics and modest-memory PCs.
- Never bundle or advertise Google Play certification unless it is actually obtained.
- Keep the runtime's upstream notices, licences, and attribution intact.
