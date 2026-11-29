# Windows x64 JNI varargs crash investigation

## Observed failure

A native Windows x64 run of the SaiSathwika APK reached:

- ARM64 guest bytecode VM ready
- Android content providers started
- MainActivity selected as launcher
- Luna UI overlay initialised and parsed 36 guest UI elements

The process then exited with Windows status `0xC0000005` (access violation).

## Source-level cause candidate

The bundled Project Lunaria 2026.11.24 source contains `jvm_va_from_jvalues()` in `src/jvm/jvm.c`. Its `JNIEnv_*A` adapters receive a `jvalue[]` and construct a `va_list` so host JNI stubs can consume the arguments.

The old conditional handled Darwin ARM64 specially, then treated every `__x86_64__` build as System V AMD64. That System V `va_list` representation contains GP/FP register offsets and a register-save-area pointer. Windows x64 uses a different varargs ABI; the `jvalue` slots can be exposed as the Windows x64 argument-area pointer after the existing narrow-value/float promotions.

The supplied crash dump's earlier inspection reported a read access violation at address `0xB000000030`, consistent with a bad pointer being interpreted as a JNI function-table/argument pointer. This is consistent with, but does not independently prove, the varargs ABI diagnosis.

## Fix carried by DroidBox

`patches/lunaria-win64-va-list.patch` adds a Windows x64 branch before the generic `__x86_64__` branch:

- `_WIN64 && __x86_64__`: point `va_list` at the promoted 8-byte `jvalue` slots.
- Other x86_64 systems: retain the existing System V register-save-area layout.
- Darwin ARM64 and other existing ABI paths remain unchanged.

The Windows release workflow now builds the pinned Lunaria 2026.11.24 source with this patch instead of bundling the unmodified prebuilt binary. The patch is applied with `git apply --check` before compilation.

## Validation gate

The Windows release smoke test must confirm all of the following:

1. EGL initialises.
2. The test Activity reaches `onResume()`.
3. The guest UI is parsed.
4. The runtime does not exit with a non-zero status during the test window.
5. A non-black compositor frame is captured.

A CI build alone is not proof that SaiSathwika or arbitrary APKs work. The app-specific test must be repeated on the user's Windows machine after installing a build containing the patched runtime. APK execution remains unsandboxed; only trusted APKs should be run.

## Source and licence

- Project Lunaria: https://github.com/yui0/lunaria
- Pinned source tag: https://github.com/yui0/lunaria/tree/2026.11.24
- Licence: Mozilla Public License 2.0 (MPL-2.0)

The patch changes only the Lunaria runtime source and is carried separately from DroidBox's Windows launcher code.
