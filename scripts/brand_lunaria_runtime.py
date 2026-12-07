#!/usr/bin/env python3
"""Apply the NKK DroidBox product skin to the pinned Lunaria runtime at build time.

The upstream runtime source remains pinned and unmodified in Git history. This
small, deterministic patch changes only user-facing window/splash labels and
keeps explicit Project Lunaria attribution in the runtime boot screen.
"""
from pathlib import Path
import sys

SOURCE = Path("runtime/lunaria/src/luna_boot.c")

REPLACEMENTS = (
    (
        '"<div class=\\"wordmark\\">LUNARIA</div>"',
        '"<div class=\\"wordmark\\">DROIDBOX</div>"',
    ),
    (
        '"<div id=\\"dex\\" class=\\"sub\\"></div>"',
        '"<div id=\\"dex\\" class=\\"sub\\">POWERED BY PROJECT LUNARIA</div>"',
    ),
    (
        '"Lunaria — Preparing application"',
        '"NKK DroidBox — Preparing application"',
    ),
    (
        'glfwSetWindowTitle(window, "Lunaria")',
        'glfwSetWindowTitle(window, "NKK DroidBox")',
    ),
)

def main() -> None:
    if not SOURCE.is_file():
        raise SystemExit(f"Pinned Lunaria source file not found: {SOURCE}")
    content = SOURCE.read_text(encoding="utf-8")
    for old, new in REPLACEMENTS:
        count = content.count(old)
        if count != 1:
            raise SystemExit(f"Expected exactly one branding anchor ({count} found): {old}")
        content = content.replace(old, new, 1)
    if "POWERED BY PROJECT LUNARIA" not in content or ">DROIDBOX</div>" not in content:
        raise SystemExit("DroidBox/Lunaria boot attribution verification failed.")
    SOURCE.write_text(content, encoding="utf-8")
    print("Applied NKK DroidBox runtime splash and window branding; Project Lunaria attribution retained.")

if __name__ == "__main__":
    main()
