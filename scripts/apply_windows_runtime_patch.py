#!/usr/bin/env python3
"""Apply DroidBox's Windows x64 ABI and branding fixes to the pinned runtime source.

This intentionally uses exact, fail-closed source replacements instead of relying
on patch hunk offsets that have proven brittle across Git's Windows checkout.
"""
from pathlib import Path

def replace_once(path: str, old: str, new: str) -> None:
    file_path = Path(path)
    if not file_path.is_file():
        raise SystemExit(f"Required upstream source file is missing: {path}")
    source = file_path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(
            f"Expected exactly one match in {path}, found {count}. "
            "The pinned upstream source may have changed; refusing an unsafe patch."
        )
    file_path.write_text(source.replace(old, new, 1), encoding="utf-8", newline="\n")
    print(f"Patched {path}")

replace_once(
    "src/jvm/jvm.c",
    "#elif defined(__x86_64__)\n  struct {",
    """#elif defined(_WIN64) && defined(__x86_64__)
  /* Windows x64 va_list is a pointer to the 8-byte argument slots.
   * The jvalue array already has the required slot layout, and narrow
   * integer/float values were promoted above. Do not use the SysV AMD64
   * register-save-area structure on the Windows ABI. */
  v->ap = (va_list)(uintptr_t)args;
#elif defined(__x86_64__)
  struct {""",
)

replace_once(
    "src/luna_boot.c",
    'window = glfwCreateWindow(width, height, "Lunaria — Preparing application", NULL, NULL);',
    'window = glfwCreateWindow(width, height, "NKK DroidBox — Preparing application", NULL, NULL);',
)

replace_once(
    "src/luna_boot.c",
    'if (!use_pbuffer && window) glfwSetWindowTitle(window, "Lunaria");',
    'if (!use_pbuffer && window) glfwSetWindowTitle(window, "NKK DroidBox");',
)
print("NKK DroidBox Windows runtime source patch completed.")
