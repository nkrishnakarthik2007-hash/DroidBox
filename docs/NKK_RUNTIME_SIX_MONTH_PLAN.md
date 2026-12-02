# NKK Runtime — six-month engineering plan

## Non-negotiable project rules

1. NKK Runtime is a separate implementation. Lunaria is not a build dependency, runtime backend, packaged executable, or source subtree for this project.
2. External projects (Setu, Windroid, Winedroid, Waydroid, AOSP/ART, Android Emulator and others) are research references. No code is copied without a deliberate licence and provenance review.
3. Copyright notices identify the actual authors. NKK claims copyright only over original NKK-authored code and original assets.
4. No claim of Android compatibility without a named APK, Windows build, test procedure, logs and result.
5. The current production/preview installer is not silently broken. Lunaria-based packaging must be retired only when a replacement passes the defined migration gate. Until then it is a legacy build, not the new NKK runtime.
6. APK execution is not a security sandbox. Never market it as safe isolation until independently validated.

## Product architecture

- **DroidBox Host:** native Windows app library, settings, install/uninstall, app windows and diagnostics.
- **NKK Runtime Core:** package formats, manifest/resource metadata, DEX parsing, verifier, instruction decoder and execution engine.
- **Android Compatibility Services:** Java/Kotlin runtime integration, Android framework APIs, Binder/service model, package manager, storage, permissions, intents and lifecycle.
- **Graphics/Input:** Android view/rendering APIs, surfaces, text, accessibility, keyboard/mouse/touch and composition.
- **Platform Bridge:** Windows process/window management, filesystem, networking, audio and graphics.
- **Compatibility Backends:** pluggable backends behind a stable contract. A native interpreter is the primary research track. A system-image/virtualization backend is a separately evaluated compatibility option, not silently embedded into the native engine.

## Six-month milestones

### Month 1 — Foundations and APK intelligence
- APK ZIP inventory and safe path validation.
- Binary AndroidManifest.xml reader.
- DEX header, string/type/proto/field/method/class metadata readers.
- Multi-DEX inventory and malformed-input fuzz tests.
- Runtime command-line harness and structured logs.
- Deliverable: inspect APKs reliably without executing them.

### Month 2 — DEX instruction engine
- Instruction format table and decoder.
- Register-file model, method frames, branches and exception regions.
- Unit tests generated from small, known bytecode fixtures.
- Deliverable: execute a deliberately tiny, self-authored DEX test program.

### Month 3 — Runtime object model and Java compatibility
- Heap/object model, class loader, method dispatch and primitive/reference types.
- String, arrays, exceptions, reflection subset and core library strategy.
- Compare feasible integration of licensed AOSP components against writing each component ourselves.
- Deliverable: run a small Java/DEX console-style test program.

### Month 4 — Android application framework slice
- Activity/task lifecycle subset.
- Context, Intent, Bundle, resources and basic storage APIs.
- Package metadata and permission model.
- Deliverable: launch a minimal self-authored Android APK with a documented supported API subset.

### Month 5 — Windows graphics and interaction
- Window/surface lifecycle, 2D drawing, text shaping, input dispatch and resize.
- Clipboard and controlled file bridge.
- CPU/GPU fallback measurements on integrated graphics.
- Deliverable: interactive simple Android UI in a Windows window.

### Month 6 — Compatibility, reliability and migration decision
- Test open-source APKs across declared API/ABI categories.
- Crash reporting, diagnostics, resource measurements and regression tests.
- Decide which APIs require an optional system-runtime backend.
- Retire the legacy packaged backend only if the NKK replacement passes the migration gate.
- Deliverable: alpha with a truthful compatibility matrix, not a promise that every APK works.

## Architecture decision: native engine versus Android system backend

A native DEX interpreter plus reimplemented Android APIs can be lightweight and Windows-native, but it must reproduce a very large Android platform surface. Modern apps may depend on ART behavior, JNI/native libraries, Binder services, Android framework classes, WebView/Chromium, graphics APIs, codecs and Google services.

A full Android userspace in a virtualized/container-like backend can offer broader compatibility, but has higher resource costs and Windows integration complexity. Waydroid's Linux container model depends on Linux namespaces and Binder/kernel interfaces, so it cannot simply be transplanted to Windows. Setu/Windroid-style interpreters are useful architectural references but do not prove broad production compatibility.

Therefore, keep backends modular. The primary NKK native track must be measured app-by-app. Evaluate an optional Android system image backend only if the native track cannot reasonably support important app categories.

## Acceptance gates

- Parser gate: valid and invalid APK/DEX corpus passes.
- Execution gate: deterministic bytecode tests pass with no undefined behavior.
- Framework gate: each implemented Android API has tests and documented semantics.
- UI gate: input, rendering, resize, DPI and text tests pass.
- Stability gate: repeated launch/exit and crash recovery pass.
- Performance gate: idle and active RAM/CPU are measured on named hardware.
- Migration gate: target apps pass on Windows 11; user data migration is verified; installer contains no legacy runtime binaries or folders; diagnostics identify NKK Runtime version.

## Licensing and branding

- Keep a component-level SBOM and licence inventory.
- Keep Apache-2.0, MIT, BSD, MPL, GPL and other required notices for any dependencies actually used.
- Do not relicense third-party code as NKK-owned.
- Use an NKK copyright line only on original source files, for example: Copyright (c) 2026 NKK.
- Marketing claims must match the tested compatibility matrix and security model.
