#!/usr/bin/env python3
"""Apply the DroidBox Windows storage-path fix to the pinned Lunaria source.

Lunaria reverses staged host paths into Android paths. On Windows, stat()
can report colliding file identifiers for a directory and a staged APK.
The old inode-only comparison could therefore misidentify ANDROID_FILES_DIR
as base.apk. APK/split identity must only be inferred for regular files.
"""
from pathlib import Path
import sys

source = Path("runtime/lunaria/src/arm_exec.cpp")
if not source.is_file():
    raise SystemExit(f"ERROR: expected pinned Lunaria source not found: {source}")

text = source.read_text(encoding="utf-8")
old = """  auto same=[&st](const char *other) {
    struct stat o;
    return other && *other && !stat(other,&o) && o.st_dev==st.st_dev && o.st_ino==st.st_ino;
  };"""
new = """  auto same=[&st](const char *other) {
    struct stat o;
    /* Windows filesystems may expose colliding stat identifiers for a
     * directory and a staged APK. Only regular files can be APK/split
     * identity matches; directory paths must continue to the app-data roots. */
    return S_ISREG(st.st_mode) && other && *other && !stat(other,&o) &&
           S_ISREG(o.st_mode) && o.st_dev==st.st_dev && o.st_ino==st.st_ino;
  };"""

if new in text:
    print("Lunaria storage fix is already applied.")
elif text.count(old) == 1:
    source.write_text(text.replace(old, new, 1), encoding="utf-8", newline="\n")
    print("Applied regular-file guard to staged APK identity matching.")
else:
    raise SystemExit(
        "ERROR: expected Lunaria inode-matching block was not found exactly once; "
        "refusing to patch an unexpected upstream source revision."
    )

updated = source.read_text(encoding="utf-8")
if new not in updated:
    raise SystemExit("ERROR: storage fix verification failed after patching.")
print("PASS: directory paths can no longer be mistaken for staged APK files.")

# Windows HANDLE values are pointer-sized. The upstream CDP host formats
# inherited pipe handles with %lu, which is only 32 bits on 64-bit Windows
# (LLP64). Preserve the complete handle value passed to Chromium.
cdp_source = Path("runtime/lunaria/src/webview_cdp_host_windows.c")
if not cdp_source.is_file():
    raise SystemExit(f"ERROR: expected Windows CDP host source not found: {cdp_source}")

cdp_text = cdp_source.read_text(encoding="utf-8")
old_format = 'L"--remote-debugging-io-pipes=%lu,%lu "'
new_format = 'L"--remote-debugging-io-pipes=%llu,%llu "'
old_casts = 'browser, (unsigned long)(uintptr_t)child_read,\n                         (unsigned long)(uintptr_t)child_write, profile);'
new_casts = 'browser, (unsigned long long)(uintptr_t)child_read,\n                         (unsigned long long)(uintptr_t)child_write, profile);'
if new_format in cdp_text and new_casts in cdp_text:
    print("Windows CDP handle-width fix is already applied.")
elif cdp_text.count(old_format) == 1 and cdp_text.count(old_casts) == 1:
    cdp_text = cdp_text.replace(old_format, new_format, 1)
    cdp_text = cdp_text.replace(old_casts, new_casts, 1)
    cdp_source.write_text(cdp_text, encoding="utf-8", newline="\\n")
    print("Applied pointer-width-safe formatting to inherited Windows CDP handles.")
else:
    raise SystemExit(
        "ERROR: expected Windows CDP handle formatting was not found exactly once; "
        "refusing to patch an unexpected upstream source revision."
    )

verified_cdp = cdp_source.read_text(encoding="utf-8")
if new_format not in verified_cdp or new_casts not in verified_cdp:
    raise SystemExit("ERROR: Windows CDP handle-width fix verification failed.")
print("PASS: Windows CDP pipe handles retain their full pointer-sized values.")
