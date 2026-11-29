import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "apply_windows_runtime_patch.py"

JVM_SOURCE = """#if defined(__APPLE__) && defined(__aarch64__)
  /* Darwin arm64 uses a pointer to the 8-byte stack vararg slots. */
  v->ap = (va_list)(uintptr_t)args;
#elif defined(__x86_64__)
  struct {
    unsigned gp_offset, fp_offset;
    void *overflow, *reg_save;
"""
BOOT_SOURCE = """window = glfwCreateWindow(width, height, "Lunaria — Preparing application", NULL, NULL);
if (!use_pbuffer && window) glfwSetWindowTitle(window, "Lunaria");
"""
LOADER_SOURCE = """#include <stdio.h>
#include <elf.h>
"""
LINKER_SOURCE = """#include <elf.h>
"""
ARM_EXEC_SOURCE = """#include <elf.h>
"""
MAKEFILE_SOURCE = """unzip -Z1 "$(BUILD_TOOLS_CACHE)" '*/renderscript/lib/intermediates/arm64-v8a/$(1)' | head -1
"""


class WindowsRuntimePatchTests(unittest.TestCase):
    def make_fixture(self, root: Path, boot_source: str = BOOT_SOURCE) -> None:
        (root / "src" / "jvm").mkdir(parents=True)
        (root / "src" / "jvm" / "jvm.c").write_text(JVM_SOURCE, encoding="utf-8")
        (root / "src" / "luna_boot.c").write_text(boot_source, encoding="utf-8")
        (root / "src" / "loader.c").write_text(LOADER_SOURCE, encoding="utf-8")
        (root / "src" / "arm_exec.cpp").write_text(ARM_EXEC_SOURCE, encoding="utf-8")
        (root / "Makefile").write_text(MAKEFILE_SOURCE, encoding="utf-8")
        (root / "src" / "linker").mkdir(parents=True)
        (root / "src" / "linker" / "linker.h").write_text(LINKER_SOURCE, encoding="utf-8")

    def test_applies_windows_abi_elf_header_and_branding(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.make_fixture(root)
            result = subprocess.run(
                [sys.executable, str(SCRIPT)],
                cwd=root,
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(result.returncode, 0, result.stderr)
            jvm = (root / "src" / "jvm" / "jvm.c").read_text(encoding="utf-8")
            boot = (root / "src" / "luna_boot.c").read_text(encoding="utf-8")
            loader = (root / "src" / "loader.c").read_text(encoding="utf-8")
            linker = (root / "src" / "linker" / "linker.h").read_text(encoding="utf-8")
            arm_exec = (root / "src" / "arm_exec.cpp").read_text(encoding="utf-8")
            makefile = (root / "Makefile").read_text(encoding="utf-8")
            header = (root / "src" / "droidbox_elf_compat.h").read_text(encoding="utf-8")
            self.assertIn("#elif defined(_WIN64) && defined(__x86_64__)", jvm)
            self.assertIn("v->ap = (va_list)(uintptr_t)args;", jvm)
            self.assertIn("#elif defined(__x86_64__)", jvm)
            self.assertIn('"NKK DroidBox — Preparing application"', boot)
            self.assertIn('glfwSetWindowTitle(window, "NKK DroidBox")', boot)
            self.assertNotIn('"Lunaria"', boot)
            self.assertIn('#include "droidbox_elf_compat.h"', loader)
            self.assertIn("#include <elf.h>", loader)
            self.assertIn('#include "../droidbox_elf_compat.h"', linker)
            self.assertIn("#include <elf.h>", linker)
            self.assertIn('#include "droidbox_elf_compat.h"', arm_exec)
            self.assertIn("#include <elf.h>", arm_exec)
            self.assertIn("grep -E '/renderscript/lib/intermediates/arm64-v8a/$(1)$'", makefile)
            self.assertIn("_Static_assert(sizeof(Elf64_Ehdr) == 64", header)
            self.assertIn("_Static_assert(sizeof(Elf32_Phdr) == 32", header)

    def test_source_mismatch_fails_without_partially_modifying_files(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.make_fixture(root, boot_source=BOOT_SOURCE.replace('"Lunaria"', '"Changed upstream"'))
            jvm_path = root / "src" / "jvm" / "jvm.c"
            boot_path = root / "src" / "luna_boot.c"
            loader_path = root / "src" / "loader.c"
            linker_path = root / "src" / "linker" / "linker.h"
            arm_exec_path = root / "src" / "arm_exec.cpp"
            makefile_path = root / "Makefile"
            original_jvm = jvm_path.read_text(encoding="utf-8")
            original_boot = boot_path.read_text(encoding="utf-8")
            original_loader = loader_path.read_text(encoding="utf-8")
            original_linker = linker_path.read_text(encoding="utf-8")
            original_arm_exec = arm_exec_path.read_text(encoding="utf-8")
            original_makefile = makefile_path.read_text(encoding="utf-8")
            result = subprocess.run(
                [sys.executable, str(SCRIPT)],
                cwd=root,
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Expected exactly one match", result.stderr)
            self.assertEqual(jvm_path.read_text(encoding="utf-8"), original_jvm)
            self.assertEqual(boot_path.read_text(encoding="utf-8"), original_boot)
            self.assertEqual(loader_path.read_text(encoding="utf-8"), original_loader)
            self.assertEqual(linker_path.read_text(encoding="utf-8"), original_linker)
            self.assertEqual(arm_exec_path.read_text(encoding="utf-8"), original_arm_exec)
            self.assertEqual(makefile_path.read_text(encoding="utf-8"), original_makefile)
            self.assertFalse((root / "src" / "droidbox_elf_compat.h").exists())


if __name__ == "__main__":
    unittest.main()
