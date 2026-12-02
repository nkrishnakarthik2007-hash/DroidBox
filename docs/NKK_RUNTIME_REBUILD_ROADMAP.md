# NKK Runtime — Clean-Room Rebuild Roadmap

**Status:** active engineering plan; runtime implementation is not yet an APK executor.

## Product decision
DroidBox is the product. NKK Runtime is the NKK-authored compatibility engine under it. The launcher, installer, diagnostics, app library, settings, update service and user experience remain NKK product work.

The current Lunaria integration is a temporary research baseline, not the final engine identity. It stays isolated behind the runtime interface while the independent implementation grows. When the NKK engine passes the same regression suite, we can switch the default backend and remove the temporary backend from the product build.

## Clean-room policy
The NKK runtime implementation will be written independently. Public specifications and observable behavior may guide compatibility, but source code from Lunaria, Stubuika, Android or other engines must not be copied into this implementation. Keep design notes, test fixtures, provenance and dependency licences in the repository.

Existing third-party components already present in DroidBox retain their notices and obligations for as long as they are distributed. Removing a product-facing brand is not permission to remove legally required attribution.

## Why this is a major project
An APK is not a self-contained Windows program. A usable compatibility runtime needs package parsing, binary Android manifests and resources, DEX loading and execution, Java semantics, Android framework APIs, Activity lifecycle, UI widgets, text shaping, graphics, input, storage, networking, permissions, media, JNI and ARM native-library support. A small DEX interpreter alone is not an Android runtime.

## Milestone gates
| Milestone | Deliverable | Exit gate |
|---|---|---|
| M0 — Foundation | NKK Runtime workspace, lifecycle model, protocol specification | Reproducible Windows CI build and tests |
| M1 — Package intake | Bounded APK reader, manifest and DEX inventory | Malformed/oversized archive tests pass |
| M2 — DEX core | DEX parser, verifier subset, interpreter subset | Opcode and verifier conformance tests pass |
| M3 — Java core | Class loading, exceptions, strings, arrays, threads subset | Deterministic VM tests pass |
| M4 — Android core | Context, lifecycle, intents, handlers, files, preferences | Minimal Activity test APK passes |
| M5 — UI | Basic views, text, layout, input and window composition | Visible, interactive test APK passes on Windows |
| M6 — Platform services | Networking, permissions, media, graphics and audio | Per-feature regression suites pass |
| M7 — Native ABI | ELF loading, ARM translation and JNI | Native-code test APKs pass |
| M8 — Product switch | NKK Runtime becomes default backend | Regression suite passes and rollback is available |

## Immediate next tasks
1. Specify a versioned JSON-lines host protocol with hello, install, launch, stop, event, log and crash messages.
2. Add a Windows CI job for the Rust workspace.
3. Implement a bounded APK ZIP inventory reader with adversarial archive tests.
4. Add binary AndroidManifest.xml parsing and package metadata extraction.
5. Define the DEX data model and parser tests before implementing execution.
6. Keep the current backend explicitly experimental until NKK Runtime can pass the same tests.

## Non-goals for the first prototype
- Google Play certification or bundled proprietary Google services.
- Universal APK compatibility.
- Every game or app with native ARM libraries.
- Claiming a security sandbox before a tested isolation boundary exists.
- Requiring users to install Android Studio, a full Android OS image or a heavyweight emulator.

## Current crash evidence
The supplied 2026-12-02 diagnostics show the DroidBox WPF launcher starts and renders. The selected APK's native runtime process starts, reaches guest rendering activity in the log, and then exits with Windows status -1073741819 (0xC0000005, access violation). The log bundle alone does not identify the faulting instruction or module; a Windows crash dump and symbolicated stack are needed before assigning a root cause.

The crash remains a tracked compatibility regression. Do not hide it by treating process start or first-frame output as a successful app launch.
