# DroidBox

**Android apps. Windows freedom.**  
An NKK-led open-source project exploring Android APK compatibility on Windows without booting a complete Android desktop.

DroidBox is a native Windows 11 launcher with a local Android-package library and an experimental Windows runtime integration. APK inspection and package management are separate from Android execution.

## Product experience

- Windows-native WPF application with a custom NKK title bar, opaque dark surfaces, minimise/maximise/restore/close controls, and immersive F11 mode.
- Responsive local APK library with real package icons where available, Add app, selection, launch and removal.
- Supports APK, XAPK, APKM, APKS and AAB package intake.
- Runtime components are managed by DroidBox; ordinary users do not need to browse for an executable.
- Dedicated Diagnostics & activity window with readable logs, severity filters, local log-folder access, and a PowerShell log-bundle command.
- Branded NKK application icon, installer, Start menu/taskbar identity, startup splash, and in-app updates.
- Footer attribution: **Made with ♥ by NKK**.

## Current status

- The Windows shell and pinned Lunaria Windows x64 runtime build through GitHub Actions; the feature branch produces a self-contained Windows x64 Velopack installer preview.
- Latest published stable release: [v0.1.112](https://github.com/nkrishnakarthik2007-hash/DroidBox/releases/tag/v0.1.112) (2026-11-28).
- Draft PR #11 pins Lunaria source and builds a Windows x64 runtime from source. Latest validated head `f821d0b` passed Windows shell, runtime source-build, smoke-APK and integrated installer/native-smoke workflows. The integrated test observes the JNI varargs regression probe, initializes ANGLE/EGL, reaches Android Activity `onResume`, parses the guest UI, and captures a non-black compositor frame from the NKK smoke-test APK. The subsequent discovery-startup cleanup commit is awaiting its own CI result.
- This is a meaningful CI rendering milestone, not a physical-device result. The user's original crash reproducer still needs to be retested on the actual Windows 11 laptop before the runtime is promoted or released.
- Your own APK may still fail because Android API coverage, native libraries, graphics, WebView and device-specific behavior vary.
- APK execution is not sandboxed. Only run APKs you trust.

## Diagnostics without GitHub sign-in

DroidBox stores application and runtime logs under:

`%LOCALAPPDATA%\DroidBox\Logs`

Open **Diagnostics & activity** and choose **Copy PowerShell command**. Paste the command into Windows PowerShell and run it. It creates a sanitized ZIP of the five most recent logs on your Desktop. Attach that ZIP to the development conversation. No GitHub CLI or GitHub sign-in is required; APK files are never included.

See [diagnostic reporting details](docs/DIAGNOSTIC-REPORTING.md).

## App discovery

DroidBox's **Discover apps** entry opens the app-discovery launcher supplied by Project Lunaria, sharing the same persistent runtime data and package cache as normal launches. DroidBox watches Lunaria's `downloads` cache folder and automatically imports completed APK/XAPK/APKM/APKS/AAB downloads into its own app library without launching them. Lunaria currently documents app discovery through APKPure search; check the package ID and publisher before downloading. The Amazon Appstore Windows integration is discontinued, so DroidBox does not pretend to provide that retired Windows service.

## Runtime and open-source acknowledgements

**Built with help from [Project Lunaria](https://github.com/yui0/lunaria).** DroidBox integrates and adapts the Lunaria Android runtime as its execution foundation while NKK develops the Windows launcher, integration, packaging, diagnostics and product experience. Project Lunaria is distributed under the **Mozilla Public License 2.0 (MPL-2.0)**; its original copyright, attribution and licence notices are retained with the runtime, and applicable source changes are published in accordance with the licence. This acknowledgement recognises the upstream project's work; Project Lunaria's authors do not endorse DroidBox.

## Build the Windows shell

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
python scripts/create_windows_icon.py
dotnet build windows/DroidBox.Windows.csproj --configuration Release
dotnet run --project windows/DroidBox.Windows.csproj
```

## Feedback

Use the [DroidBox feedback page](https://nkrishnakarthik2007-hash.github.io/DroidBox/) to report installation experience, compatibility problems and feature requests. The page opens a public GitHub issue draft for review; do not include passwords, private APKs, personal files or other sensitive information.

## Development rules

Every user-facing change must update the applicable documentation, changelog, tests and third-party licence notices in the same change. Experimental features must not be described as working until they have been tested and the result recorded.

## Project identity

**DroidBox** — Android, meet Windows.  
Made with **♥ by NKK**.
