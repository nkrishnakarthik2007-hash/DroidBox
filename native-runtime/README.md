# NKK Native Runtime

This directory is the clean-room foundation for the NKK-owned Android compatibility runtime.

**Current status: architecture and lifecycle foundation only. It does not execute APKs yet.**

The runtime is separate from the WPF launcher. The launcher will talk to this engine through a versioned process protocol; it must not depend on a specific upstream executable.

## Engineering rules
- Implement NKK-authored code in this tree. Do not copy implementation code from Lunaria, Stubuika, Android, or another runtime.
- Use public Android specifications, documented file formats, and independently written tests as references.
- Keep a dependency and licence inventory. Review third-party libraries before inclusion.
- Preserve required notices for third-party components that remain in the product.
- Unsupported Android APIs must return a clear, testable unsupported result.
- Never execute an APK during import or inspection. Execution is an explicit user action.
- A separate process is not automatically a security sandbox. Do not advertise one until implemented and tested.

## Planned layers
1. Host protocol and supervisor — process lifecycle, structured IPC, cancellation and crash reporting.
2. Package layer — bounded APK/ZIP reader, manifest/resources/DEX inventory and signature metadata.
3. DEX engine — verifier, bytecode model, interpreter, exceptions, class loading and JNI boundary.
4. Core Android API — application context, lifecycle, intents, handlers/loopers, preferences, files and permissions.
5. UI toolkit — resources, layouts, widgets, text shaping, accessibility and input.
6. Graphics/media — surface composition, OpenGL ES compatibility, audio and media codecs.
7. Native ABI — ARM32/ARM64 ELF loading and instruction translation; a major compatibility milestone.
8. App windows — one resizable Windows window per guest Activity, integrated with DroidBox.

## First target
Start with a narrow, measurable API subset and a purpose-built test APK. The first milestones are deterministic package parsing, DEX verification, a small Java Activity lifecycle, basic widgets, input, private storage and repeatable shutdown — not universal APK support.

## Build
The workspace uses stable Rust. From this directory run cargo test --workspace, cargo fmt --all -- --check, and cargo clippy --workspace --all-targets -- -D warnings.
