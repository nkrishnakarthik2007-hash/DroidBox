# NKK Runtime

An original Android-compatibility runtime project maintained by NKK.

## Independence rule

This crate has no Lunaria dependency and does not use Lunaria source code. Lunaria may be studied as external reference material only. No Lunaria executable, source folder, or branding is part of this runtime crate.

## Current implementation

- Bounds-checked DEX header parser.
- Validation of DEX magic, version format, file/header sizes, endian tag and fixed-width ID tables.
- Unit tests for valid and malformed inputs.

This is not yet a DEX interpreter, Android framework, ART implementation, or a runtime capable of launching ordinary APKs.

## Engineering direction

Build the runtime in independent layers: package reader, binary Android manifest/resource readers, DEX metadata and instruction decoder, execution engine, Android API compatibility services, graphics/input, process lifecycle, and Windows host integration.

Compatibility backends will be evaluated separately. Third-party code may be integrated only with explicit licence review, attribution and notices. NKK copyright applies only to original NKK-authored work.

## Current status

The initial DEX header parser is a metadata-only component. The separate NKK Runtime Manager prototype is being developed to control a user-installed Android Emulator and ADB on Windows. The AOSP-based emulator path is the current execution strategy; this crate is not an APK execution engine.
