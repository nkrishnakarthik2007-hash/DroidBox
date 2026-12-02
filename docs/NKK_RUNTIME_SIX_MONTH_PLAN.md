# NKK Runtime — six-month AOSP-based engineering plan

## Product decision

NKK DroidBox will be an NKK-branded Android runtime product built around permitted AOSP components and NKK-authored Windows integration. Lunaria is not part of the target architecture. It may be studied as historical reference only; do not ship its executable, source, folders, submodule or branding.

This means we can own the product identity and our original code without pretending that upstream Android code was written by NKK. Retain every required third-party copyright, licence and NOTICE file. See [ADR-002](ADR-002-AOSP-BASED-NKK-RUNTIME.md).

## Target architecture

- **NKK DroidBox Host:** native Windows app library, settings, install/uninstall, per-app launch controls, diagnostics, updates and branded UX.
- **NKK Runtime Platform:** an AOSP-based Android system image with ART, Android framework and platform services.
- **Windows Virtualization Adapter:** manages the selected Android guest through a Windows-supported virtualization path; initial prototype uses the official Android Emulator / QEMU with WHPX.
- **NKK Integration Bridge:** ADB-based install/launch/logging, clipboard and controlled file transfer, app lifecycle management and later window integration.
- **NKK Original Components:** APK intake/inspection, runtime manager, app catalog, Windows host bridge, crash reporting, resource governor, updater/rollback, original UI and tests.
- **Optional compatibility backends:** Cuttlefish for Linux-based development/testing and other candidates only after an evidence-based evaluation.

The first practical target is one Android guest with an NKK-branded host and a working app-launch workflow. Showing each Android app in its own native Windows window is a later milestone and must be proven technically; it is not promised in the first prototype.

## Why AOSP-first

AOSP supplies the Android platform implementation, including the runtime and framework. Reimplementing ART plus the framework and services from scratch would be an enormous compatibility project. The NKK project should focus original engineering effort on Windows integration, product experience, performance controls and selected platform modifications.

AOSP is mostly Apache-2.0, but not every component has the same licence. Audit the exact files and binaries included in each build. No Google Play Store or Google Mobile Services are included by default; they are separate proprietary products and cannot be assumed available.

## Hardware/build strategy

The developer laptop has 16 GB RAM and a 256 GB SSD. Google's current AOSP source-build guide specifies at least 64 GB RAM and 400 GB free disk for a full checkout/build. Therefore:
- Do not attempt a full AOSP source checkout/build on the laptop.
- Start with official prebuilt x86_64 Android Emulator system images and the Windows Emulator.
- Use WHPX hardware acceleration where available.
- Build NKK's host/integration code locally and in CI.
- If custom AOSP images are needed, use a suitable Linux build host or an appropriately provisioned runner. Do not add paid cloud services without explicit approval.
- Cuttlefish is a Linux/KVM virtual-device option for CI/research, not assumed to run natively on Windows.

## Six-month milestones

### Month 1 — Prove the AOSP guest on Windows
- Install and pin Android SDK Platform Tools and Android Emulator versions.
- Identify a suitable x86_64 AOSP system image.
- Verify WHPX/virtualization availability.
- Boot a clean guest, connect with ADB, install and launch a self-authored APK.
- Record boot time, idle/active RAM, CPU, disk footprint and graphics mode.
- Deliverable: reproducible Windows 11 guest boot and APK launch.

### Month 2 — NKK Runtime Manager
- Create a dedicated runtime manager service/process.
- Provision, start, stop, reset and update the guest.
- Add ADB device discovery and health checks.
- Keep app data persistent across DroidBox restarts.
- Add readable diagnostics and recovery after guest crashes.
- Deliverable: DroidBox can manage the guest without users manually opening SDK tools.

### Month 3 — App compatibility and integration
- Install APK, split APK and app bundle-derived packages where supported.
- Parse manifest metadata and show app names/icons.
- Implement launch, force-stop, uninstall, log capture and app-specific data mapping.
- Test WebView, networking, storage, permissions and notifications.
- Deliverable: several named test apps work with documented results.

### Month 4 — Windows experience
- Integrate guest display into the NKK-branded app experience.
- Test resizing, DPI, keyboard/mouse, clipboard and file sharing.
- Investigate per-app window presentation and Android task/window mapping.
- Deliverable: polished NKK-branded Android app experience; clearly document any single-guest display limitation.

### Month 5 — Performance and reliability
- Tune guest CPU/RAM allocation and startup/shutdown.
- Measure idle and active resource use on the actual laptop.
- Test sleep/resume, network changes, repeated launch/exit and recovery.
- Evaluate SwiftShader/software graphics fallback versus host GPU acceleration.
- Deliverable: repeatable benchmark and stability report.

### Month 6 — Branding, licensing and release readiness
- Replace all Lunaria runtime packaging and references in the production build path.
- Create NKK Runtime versioning, signed update metadata and rollback.
- Generate SBOM and licence notices for the exact included AOSP/Emulator components.
- Test migration and preserve existing APK/data folders.
- Publish a truthful compatibility matrix and alpha installer only after acceptance gates pass.

## Acceptance gates

1. **Boot:** clean guest starts on supported Windows 11 hardware.
2. **Install/launch:** test APK installs and launches via DroidBox.
3. **Core behavior:** storage, preferences, network, WebView, graphics and input checks pass.
4. **Stability:** repeated start/stop, reboot, sleep/resume and crash recovery pass.
5. **Performance:** measured RAM/CPU/startup/disk use are documented on named hardware.
6. **Integration:** user can manage apps from NKK DroidBox without manually operating emulator tools.
7. **Legal:** all upstream notices and licences are included; no unlicensed Google proprietary components.
8. **Migration:** final package contains no Lunaria executable, source folder, submodule or Lunaria runtime dependency.

## Branding and copyright

Product name and original assets: NKK DroidBox / NKK Runtime. NKK may copyright its own original code, UI, integration, build scripts, documentation and assets. AOSP and other upstream components retain their own authorship and licence notices. Do not remove notices to make the distribution appear wholly NKK-authored. Do not imply Google endorsement or Android trademark certification.
