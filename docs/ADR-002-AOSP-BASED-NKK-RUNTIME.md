# ADR-002: AOSP-based NKK Android runtime distribution

- Status: Accepted for investigation and prototype
- Date: 2026-12-02

## Decision

NKK DroidBox will use an AOSP-based Android system runtime as the primary compatibility strategy. The product will be branded, packaged, configured and maintained as NKK DroidBox / NKK Runtime. AOSP components may remain recognisably derived from upstream Android source and must retain their original copyright and licence notices.

The goal is not to claim that NKK independently authored Android. NKK owns its original launcher, integration layer, configuration, tooling, patches, original assets, and any separately authored runtime components. The distribution is an NKK product built using permitted open-source Android components.

Lunaria is removed from the target architecture. It may be inspected as historical research only; no Lunaria source, binary, submodule, branding or runtime dependency is to be added to the new NKK runtime.

## Why this direction

A small native DEX interpreter must recreate a very large portion of Android: ART behavior, Java core libraries, framework APIs, Binder services, package management, resources, graphics, WebView, media, native ABIs and system services. That is a long research effort and would initially support only a narrow APK subset.

AOSP provides a complete Android platform implementation. It is therefore a stronger compatibility base than attempting to recreate Android framework behavior from scratch. AOSP's licensing is mostly Apache 2.0, but the source tree includes components under other licences, so every distributed build needs a component-level licence audit.

## Backend candidates

### Candidate A — Official Android Emulator on Windows

- Official Android Emulator uses QEMU and can run Android system images on Windows.
- Windows hardware acceleration uses Windows Hypervisor Platform (WHPX).
- This is the first Windows-host prototype candidate because it avoids requiring a Linux KVM host.
- It is still virtualization and has memory/CPU overhead; measure startup, idle RAM, active RAM, CPU and graphics on the target laptop.
- Investigate a headless/device-window mode and app-window integration. Do not promise one native Windows window per Android app until proven.

### Candidate B — ModAVD as a technical reference (not the default dependency)\n\n- ModAVD is based on Android Emulator 37.2.10 with published patches and a Windows manager/CLI. It documents WHPX acceleration and headless operation.\n- Its documented default instance uses 6 GB RAM and requires about 1.5 GB additional free memory at boot; it also asks for recent integrated GPU Vulkan support and substantial disk space. That is a meaningful fit risk for the target 16 GB laptop.\n- Its manager, CLI, bridge and host IME are AGPL-3.0-or-later from version 0.36.0; other parts have different licences. Its emulator bundle includes QEMU (GPL-2.0), Qt (LGPL-3.0), FFmpeg (GPL-2.0-or-later) and other dependencies.\n- Therefore, do not copy its manager, bridge, assets or code into NKK without a separate licence/architecture decision. We may study its published patches and performance techniques. Prefer our own manager calling a permitted local emulator interface, or use the official Android Emulator.\n- ModAVD says its ADB and Android system images are fetched from official Google channels and are governed by the Android SDK licence; those components are not redistributed in its release. NKK must implement equivalent SDK licence acceptance and component fetching if using those official components.\n\n## Candidate C — AOSP Cuttlefish

- Cuttlefish offers high-fidelity AOSP virtual devices and is valuable for platform development and testing.
- Official Cuttlefish instructions target Linux x86/ARM hosts and require KVM.
- It is not the immediate Windows laptop runtime. Use it for Linux CI or a capable development host if available.
- Evaluate WSL2 only after proving the required virtualization/KVM interfaces are available; do not assume it works.

### Candidate D — Native NKK components

Continue original NKK code where it creates product value: APK intake and inspection, app catalog, runtime manager, Windows window/IPC bridge, diagnostics, resource governor, update/rollback system, and optional compatibility shims. Do not duplicate ART or the whole Android framework merely to claim the engine is independently authored.

## Branding and legal rules

- Product identity: NKK DroidBox / NKK Runtime.
- Use original NKK logos, icons, installer, settings, launch screens and product copy.
- Preserve upstream NOTICE, LICENSE, copyright and patent notices as required by each component's licence.
- Apache-2.0 permits redistribution and modification subject to its terms; it does not transfer copyright ownership to NKK.
- Linux kernel and other GPL/LGPL/BSD/MIT/Apache/MPL components retain their respective terms.
- Do not include Google Play services, Play Store, Google APIs requiring proprietary agreements, Google logos or Google trademarks unless separately licensed/authorised.
- Do not imply official Google/Android endorsement. Use Android only descriptively and follow trademark rules.
- Generate an SBOM and a licence manifest for every installer/runtime release.

## Laptop and build constraints

The target developer laptop has 16 GB RAM and a 256 GB SSD. Google's current AOSP build guidance calls for at least 64 GB RAM and 400 GB free disk for a full checkout/build. A full AOSP source build should therefore not be attempted on that laptop. Start with official prebuilt emulator/system images and build only NKK-owned host/integration code locally. If custom AOSP images become necessary, use a suitable Linux build machine or a properly provisioned build runner; do not silently introduce paid cloud costs.

## Migration gates

1. Identify and pin the exact official Android Emulator and AOSP system-image versions.
2. Prove a clean x86_64 AOSP image boots on Windows 11 with WHPX.
3. Install and launch a self-authored APK with adb.
4. Verify storage persistence, networking, WebView, graphics, audio and process lifecycle.
5. Integrate launch/install/log collection into the NKK DroidBox UI.
6. Test representative third-party APKs and publish a compatibility matrix.
7. Measure idle/active RAM, CPU, disk footprint and startup time on the actual target laptop.
8. Replace the Lunaria package only after the above checks pass and data migration is tested.

## Consequence

NKK DroidBox can be an NKK-branded Android runtime product while being based on AOSP, just as other commercial Android distributions use upstream open-source platform components. NKK must be transparent in third-party notices and must not claim ownership of upstream Android code.
