# Windows x64 JNI varargs crash investigation

## Observed failure

A native Windows x64 run of the SaiSathwika APK reached:

- ARM64 guest bytecode VM ready
- Android content providers started
- MainActivity selected as launcher
- Luna UI overlay initialised and parsed 36 guest UI elements

The process then exited with Windows status `0xC0000005` (access violation).

## Confirmed source-level cause

The minidump was re-opened and its exception context and captured machine code were checked directly:

- Exception: `0xC0000005`, read access violation.
- Faulting instruction: `mov (%r8), %rdx`, at `lunaria.exe+0x22EDB8`.
- `R8`, the pointer being dereferenced, was `0x000000B000000030`.
- The old System V branch writes `gp_offset = 6 * 8 = 48 = 0x30` and `fp_offset = 6 * 8 + 8 * 16 = 176 = 0xB0` into the first eight bytes of the synthetic `va_list` structure.
- On Windows x64, `va_list` is a pointer. Interpreting those two System V fields as one pointer produces exactly `0x000000B000000030`.

This exact byte-for-byte match confirms the Windows/System V `va_list` ABI mismatch as the cause of this crash, rather than merely suggesting it. The Windows branch in the patch prevents the System V structure from being written into the Windows pointer-sized `va_list`.

## Fix carried by DroidBox

`scripts/apply_windows_runtime_patch.py` applies a fail-closed source replacement that adds a Windows x64 branch before the generic `__x86_64__` branch. It requires each expected upstream source fragment to occur exactly once and stops if the pinned source differs:

- `_WIN64 && __x86_64__`: point `va_list` at the promoted 8-byte `jvalue` slots.
- Other x86_64 systems: retain the existing System V register-save-area layout.
- On Windows, replace the unavailable host `<elf.h>` dependency with a small compatibility header defining only the ELF32/ELF64 structures and constants used to inspect Android guest libraries. Compile-time size assertions guard the ELF ABI layouts (ELF32/ELF64 headers, program headers and dynamic entries).
- Other platforms continue to include their normal system `<elf.h>`; Darwin ARM64 and other existing ABI paths remain unchanged.

The Windows release workflow now builds the pinned Lunaria 2026.11.24 source with this change instead of bundling the unmodified prebuilt binary. The patch script validates all four source replacements before compilation and creates `src/droidbox_elf_compat.h` only after every upstream match passes. The unified diff in `patches/lunaria-win64-va-list.patch` is retained as a human-readable reference.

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
