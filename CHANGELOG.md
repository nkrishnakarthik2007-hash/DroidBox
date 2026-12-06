# Changelog

All notable DroidBox changes are documented here. New changes must be added at the top of the Unreleased section.

## [Unreleased]

### Fixed
- Show the installed Velopack package version in the update status instead of the .NET assembly version, which can differ from the published release version.


### Settings
- Add a dedicated runtime settings window with direct access to the bundled runtime, persistent app-data directory, package cache and runtime configuration file.


### App discovery
- Add a Discover apps entry that opens Lunaria's built-in app-discovery launcher using DroidBox's existing persistent runtime data and cache.
- Watch Lunaria's package-cache downloads folder and automatically import completed supported Android packages into the DroidBox library.
- Require discovery downloads to be unlocked and remain unchanged across multiple scan intervals before importing, reducing the risk of copying paused or incomplete files.
- Document that discovery currently uses APKPure search and that the discontinued Amazon Appstore for Windows is not presented as an available service.


### UI
- Replace translucent glass-like panels and blurred decorative layers with fully opaque, high-contrast Windows surfaces; disable the Mica backdrop for consistent rendering on older Windows hardware.
- Add visible runtime acknowledgement: “Built with help from Project Lunaria” alongside NKK's own attribution.

### Attribution
- Clarify that Project Lunaria provides the adapted Android runtime foundation while NKK develops the Windows launcher and integration; retain upstream MPL-2.0 notices and copyright attribution.


### Runtime
- Detect installed Microsoft Edge or Google Chrome and pass the browser executable to Lunaria's WebView bridge, avoiding reliance on Chrome-only executable names. Physical WebView rendering still requires runtime verification.
- Add a pinned source-built Lunaria Windows x64 pipeline and an Android JNI varargs regression probe. The integrated Windows CI smoke test passed on commit `e44620e`: it reaches Activity `onResume` and captures a visible non-black compositor frame. Physical Windows 11 laptop verification and testing with the original Sai Sathwika APK remain pending.

### Changed
- Rebranded the Windows launcher surface as **DroidBox** and added the footer attribution **Made with ♥ by NKK**.
- Removed the GitHub CLI dependency and public issue uploader from the desktop app. Diagnostics now provides a PowerShell command that creates a locally sanitized ZIP for sharing in the development conversation.
- Added persistent application startup, crash, and runtime-launch logging under `%LOCALAPPDATA%\\DroidBox\\Logs`.
- Keep the DroidBox startup splash visible until the main launcher reports its first rendered frame; report startup failures with the local log-folder path.

### Fixed
- Replaced user-facing Lunaria runtime messages with DroidBox/Android-runtime wording while preserving existing internal runtime paths and data folders.
- Fixed the runtime settings comment string after the branding update.

### Research
- Added a source-level Windows EGL investigation identifying the null native-display handoff in the exact bundled Stubuika release tag as a likely startup blocker; documented the Windows default-display/HWND validation path without claiming a verified fix.

### Added
- Added a local PowerShell diagnostic-bundle command; no GitHub CLI or account sign-in is required.
- Added a branded local diagnostics sharing panel that prepares recent logs for sharing in ChatGPT.
- Upgraded the NKK DroidBox icon generator to create seven anti-aliased Windows icon sizes for sharper taskbar, Start menu and installer branding.
- Improved diagnostic readability by classifying runtime stderr and error-like messages as ERROR, warning messages as WARNING, and normal stdout as INFO; severity filters now use the displayed classifications.
- Configured Velopack packaging with the NKK DroidBox display name, NKK publisher attribution, branded ICO for Setup/Update dialogs, and desktop/Start menu shortcuts. Velopack's normal uninstall registration is retained.
- Extended the release workflow to build and upload an installer preview artifact on pull requests without publishing a public GitHub Release.
- Added app-library search across app names, package IDs and stored APK paths.
- Added alphabetical sorting and compact app tiles for a more app-like library experience.
- Added a dedicated diagnostics window with readable log labels, search, error/warning filters, copy and open-folder actions.
- Added an NKK-branded title bar with minimise, maximise/restore and close controls.
- Added a reproducible NKK DroidBox `.ico` generator and embedded the generated icon in the Windows executable.
- Added a matching NKK monogram icon to the running app's taskbar/window identity.
- Added double-click launch from the local APK library.
- Added a one-time post-install first-launch opening of the feedback page; this does not run in portable preview mode.
- Added a persistent local APK library with import, selection and removal actions. Imported APKs are copied into the DroidBox app-data folder; removing an entry deletes only the managed copy, not the original source APK.
- Added a GitHub Actions workflow to deploy the feedback form to GitHub Pages.

### Changed
- Reworked the Windows shell window chrome: custom NKK title bar with minimise, maximise/restore and close controls.
- Added a Windows Mica backdrop and native dark title-bar attributes with graceful fallback.
- Added a release packaging step for the Stubuika Windows x64 runtime, HarfBuzz, Inter font and upstream licence notices.
- Added automatic discovery of the bundled Stubuika executable; removed manual executable selection from the primary screen.
- Added a public GitHub Pages feedback form and structured issue template.
- Added optional Windows dark-title-bar, rounded-corner and Mica backdrop attributes. These effects gracefully fall back when unsupported.
- Began moving DroidBox toward a managed runtime and app-library experience instead of asking ordinary users to select a runtime executable.

### Fixed
- Corrected the product status documentation: a runtime process exiting with code 0 does not prove that an APK rendered successfully.
- Made the post-launch status message explicitly distinguish process exit from successful Android UI rendering.
- Documented the observed Stubuika Windows graphics failure: GLFW window creation succeeds, but native EGL display initialisation fails.

### Documentation
- Added explicit requirements to update README, changelog, tests and third-party licence notices with every applicable feature change.
- Documented Stubuika's MPL-2.0 licensing and upstream relationship.

## 0.1.15
- Preview release with WPF shell, APK inspection, experimental runtime launch, diagnostics and Velopack update support.
