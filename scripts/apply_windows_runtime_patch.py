#!/usr/bin/env python3
"""Apply DroidBox's Windows x64 ABI, ELF-header and branding fixes.

Every expected upstream fragment is validated before any source is written.
"""
from pathlib import Path

WINDOWS_ELF_HEADER = r'''/* Minimal Android ELF file-format definitions used by loader.c on Windows.
 * These describe guest files (ARM/ARM64), not the Windows host executable.
 * Field order and widths follow the System V ELF ABI. */
#ifndef DROIDBOX_ELF_COMPAT_H
#define DROIDBOX_ELF_COMPAT_H
#include <stdint.h>
#define EI_NIDENT 16
#define EI_CLASS 4
#define EI_DATA 5
#define ELFDATA2LSB 1
#define ELFCLASS32 1
#define ELFCLASS64 2
#define SELFMAG 4
#define ELFMAG "\177ELF"
#define EM_ARM 40
#define EM_AARCH64 183
#define PT_LOAD 1
#define PT_DYNAMIC 2
#define DT_NULL 0
#define DT_NEEDED 1
#define DT_STRTAB 5

typedef uint16_t Elf32_Half;
typedef uint32_t Elf32_Word;
typedef int32_t Elf32_Sword;
typedef uint64_t Elf32_Xword;
typedef uint16_t Elf64_Half;
typedef uint32_t Elf64_Word;
typedef int32_t Elf64_Sword;
typedef int64_t Elf64_Sxword;
typedef uint64_t Elf64_Xword;
typedef uint64_t Elf64_Addr;
typedef uint64_t Elf64_Off;
typedef uint32_t Elf32_Addr;
typedef uint32_t Elf32_Off;

typedef struct {
  Elf32_Word st_name;
  Elf32_Addr st_value;
  Elf32_Word st_size;
  unsigned char st_info, st_other;
  Elf32_Half st_shndx;
} Elf32_Sym;

typedef struct {
  Elf64_Word st_name;
  unsigned char st_info, st_other;
  Elf64_Half st_shndx;
  Elf64_Addr st_value;
  Elf64_Xword st_size;
} Elf64_Sym;

typedef struct { Elf32_Addr r_offset, r_info; } Elf32_Rel;
typedef struct { Elf32_Addr r_offset; Elf32_Word r_info; Elf32_Sword r_addend; } Elf32_Rela;
typedef struct { Elf64_Addr r_offset, r_info; } Elf64_Rel;
typedef struct { Elf64_Addr r_offset, r_info; Elf64_Sxword r_addend; } Elf64_Rela;

typedef struct {
  unsigned char e_ident[EI_NIDENT];
  Elf32_Half e_type, e_machine;
  Elf32_Word e_version, e_entry, e_phoff, e_shoff, e_flags;
  Elf32_Half e_ehsize, e_phentsize, e_phnum, e_shentsize, e_shnum, e_shstrndx;
} Elf32_Ehdr;

typedef struct {
  unsigned char e_ident[EI_NIDENT];
  Elf64_Half e_type, e_machine;
  Elf64_Word e_version;
  Elf64_Addr e_entry;
  Elf64_Off e_phoff, e_shoff;
  Elf64_Word e_flags;
  Elf64_Half e_ehsize, e_phentsize, e_phnum, e_shentsize, e_shnum, e_shstrndx;
} Elf64_Ehdr;

typedef struct {
  Elf32_Word p_type, p_offset, p_vaddr, p_paddr, p_filesz, p_memsz, p_flags, p_align;
} Elf32_Phdr;

typedef struct {
  Elf64_Word p_type, p_flags;
  Elf64_Off p_offset;
  Elf64_Addr p_vaddr, p_paddr;
  Elf64_Xword p_filesz, p_memsz, p_align;
} Elf64_Phdr;

typedef struct { Elf32_Sword d_tag; union { Elf32_Word d_val, d_ptr; } d_un; } Elf32_Dyn;
typedef struct { Elf64_Sxword d_tag; union { Elf64_Xword d_val; Elf64_Addr d_ptr; } d_un; } Elf64_Dyn;

#if defined(__cplusplus)
static_assert(sizeof(Elf32_Ehdr) == 52, "ELF32 header layout mismatch");
static_assert(sizeof(Elf64_Ehdr) == 64, "ELF64 header layout mismatch");
static_assert(sizeof(Elf32_Phdr) == 32, "ELF32 program header layout mismatch");
static_assert(sizeof(Elf64_Phdr) == 56, "ELF64 program header layout mismatch");
static_assert(sizeof(Elf32_Dyn) == 8, "ELF32 dynamic entry layout mismatch");
static_assert(sizeof(Elf64_Dyn) == 16, "ELF64 dynamic entry layout mismatch");
static_assert(sizeof(Elf32_Sym) == 16, "ELF32 symbol layout mismatch");
static_assert(sizeof(Elf64_Sym) == 24, "ELF64 symbol layout mismatch");
static_assert(sizeof(Elf32_Rel) == 8, "ELF32 relocation layout mismatch");
static_assert(sizeof(Elf32_Rela) == 12, "ELF32 RELA layout mismatch");
static_assert(sizeof(Elf64_Rel) == 16, "ELF64 relocation layout mismatch");
static_assert(sizeof(Elf64_Rela) == 24, "ELF64 RELA layout mismatch");
#else
_Static_assert(sizeof(Elf32_Ehdr) == 52, "ELF32 header layout mismatch");
_Static_assert(sizeof(Elf64_Ehdr) == 64, "ELF64 header layout mismatch");
_Static_assert(sizeof(Elf32_Phdr) == 32, "ELF32 program header layout mismatch");
_Static_assert(sizeof(Elf64_Phdr) == 56, "ELF64 program header layout mismatch");
_Static_assert(sizeof(Elf32_Dyn) == 8, "ELF32 dynamic entry layout mismatch");
_Static_assert(sizeof(Elf64_Dyn) == 16, "ELF64 dynamic entry layout mismatch");
_Static_assert(sizeof(Elf32_Sym) == 16, "ELF32 symbol layout mismatch");
_Static_assert(sizeof(Elf64_Sym) == 24, "ELF64 symbol layout mismatch");
_Static_assert(sizeof(Elf32_Rel) == 8, "ELF32 relocation layout mismatch");
_Static_assert(sizeof(Elf32_Rela) == 12, "ELF32 RELA layout mismatch");
_Static_assert(sizeof(Elf64_Rel) == 16, "ELF64 relocation layout mismatch");
_Static_assert(sizeof(Elf64_Rela) == 24, "ELF64 RELA layout mismatch");
#endif
#endif
'''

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
        "src/loader.c",
        "#include <elf.h>",
        """#ifdef _WIN32
#include "droidbox_elf_compat.h"
#else
#include <elf.h>
#endif""",
    ),
    (
        "src/arm_exec.cpp",
        "#include <elf.h>",
        """#ifdef _WIN32
#include "droidbox_elf_compat.h"
#else
#include <elf.h>
#endif""",
    ),
    (
        "Makefile",
        """entry=`unzip -Z1 "$(BUILD_TOOLS_CACHE)" '*/renderscript/lib/intermediates/arm64-v8a/$(1)' | head -1`; \\""".replace("\\", "\"),
        """entry=`unzip -Z1 "$(BUILD_TOOLS_CACHE)" | grep -E '/renderscript/lib/intermediates/arm64-v8a/$(1)
    (
        "src/linker/linker.h",
        "#include <elf.h>",
        """#ifdef _WIN32
#include "../droidbox_elf_compat.h"
#else
#include <elf.h>
#endif""",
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

    # All source checks passed. Install the small, ABI-checked guest ELF header.
    header_path = Path("src/droidbox_elf_compat.h")
    if header_path.exists():
        raise SystemExit("Refusing to overwrite an existing src/droidbox_elf_compat.h")
    for path, source in updated_sources.items():
        path.write_text(source, encoding="utf-8", newline="\n")
        print(f"Patched {path}")
    header_path.write_text(WINDOWS_ELF_HEADER, encoding="utf-8", newline="\n")
    print(f"Created {header_path}")
    print("NKK DroidBox Windows runtime source patch completed.")

if __name__ == "__main__":
    main()
 | head -1`; \\""".replace("\\", "\"),
    ),
    (
        "src/linker/linker.h",
        "#include <elf.h>",
        """#ifdef _WIN32
#include "../droidbox_elf_compat.h"
#else
#include <elf.h>
#endif""",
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

    # All source checks passed. Install the small, ABI-checked guest ELF header.
    header_path = Path("src/droidbox_elf_compat.h")
    if header_path.exists():
        raise SystemExit("Refusing to overwrite an existing src/droidbox_elf_compat.h")
    for path, source in updated_sources.items():
        path.write_text(source, encoding="utf-8", newline="\n")
        print(f"Patched {path}")
    header_path.write_text(WINDOWS_ELF_HEADER, encoding="utf-8", newline="\n")
    print(f"Created {header_path}")
    print("NKK DroidBox Windows runtime source patch completed.")

if __name__ == "__main__":
    main()
