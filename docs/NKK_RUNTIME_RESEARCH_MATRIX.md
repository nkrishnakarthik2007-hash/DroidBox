# NKK Runtime research matrix

| Reference | Architectural idea | Useful study area | Important limitation |
|---|---|---|---|
| Setu | Native Windows DEX interpreter and framework stubs | APK parsing, DEX dispatch, UI bridge | Experimental; inspect actual implementation and licence before reuse |
| Windroid | Native Windows Android compatibility runtime | Win32 integration and API mapping | Experimental; verify repository identity, code maturity and licence |
| Winedroid | Research candidate named by project owner | Verify exact source and technical approach | Do not assume it is the same project as Windroid |
| Waydroid | Android userspace in Linux container with Binder/kernel integration | Android system services, app lifecycle, graphics integration | Linux kernel/container assumptions do not directly map to Windows |
| AOSP / ART | Android's official platform and runtime implementation | Runtime semantics, class library, verifier, framework behavior | Large system; component licences and build requirements vary |
| Android Emulator | Virtualized Android system with hardware/software acceleration | Device image, graphics, input, ABI compatibility | VM overhead and Windows hypervisor constraints |

## Initial decision

Build an original modular NKK native engine and keep compatibility backends behind an interface. Use reference projects to understand design choices, not as an excuse to copy code. Before integrating any upstream component, record its exact repository, commit, licence, copyright holders, modifications and redistribution obligations.

## Open research questions

- Which exact Winedroid repository does the project owner mean?
- Can ART runtime components be built and hosted in a Windows-compatible environment without bringing in an entire desktop Android system?
- What is the smallest realistic Android framework/API subset that supports the first target apps?
- Which graphics path is viable on Intel integrated graphics: ANGLE, Direct3D translation, software rasterization, or a hybrid?
- How should JNI/native libraries and ARM64-only APKs be handled?
- Which apps require WebView, Binder services, media codecs, Google Play services or hardware-backed features?
