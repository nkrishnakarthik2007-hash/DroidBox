#!/usr/bin/env python3
"""Apply DroidBox's Windows x64 ABI and branding fixes to pinned runtime source.

The script validates every expected source fragment before writing any file.
It deliberately fails closed if the upstream source no longer matches.
"""
from pathlib import Path

REPLACEMENTS = (
    (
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
    ),
    (
        "src/luna_boot.c",
        'window = glfwCreateWindow(width, height, "Lunaria — Preparing application", NULL, NULL);',
        'window = glfwCreateWindow(width, height, "NKK DroidBox — Preparing application", NULL, NULL);',
    ),
    (
        "src/luna_boot.c",
        'if (!use_pbuffer && window) glfwSetWindowTitle(window, "Lunaria");',
        'if (!use_pbuffer && window) glfwSetWindowTitle(window, "NKK DroidBox");',
    ),
)

def main() -> None:
    updated_sources: dict[Path, str] = {}
    for relative_path, old, new in REPLACEMENTS:
        path = Path(relative_path)
        if path not in updated_sources:
            if not path.is_file():
                raise SystemExit(f"Required upstream source file is missing: {relative_path}")
            updated_sources[path] = path.read_text(encoding="utf-8")
        source = updated_sources[path]
        count = source.count(old)
        if count != 1:
            raise SystemExit(
                f"Expected exactly one match in {relative_path}, found {count}. "
                "The pinned upstream source may have changed; refusing an unsafe patch."
            )
        updated_sources[path] = source.replace(old, new, 1)

    # Write only after all expected fragments have passed validation.
    for path, source in updated_sources.items():
        path.write_text(source, encoding="utf-8", newline="\n")
        print(f"Patched {path}")
    print("NKK DroidBox Windows runtime source patch completed.")

if __name__ == "__main__":
    main()
