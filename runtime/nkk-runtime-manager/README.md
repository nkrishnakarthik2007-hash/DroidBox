# NKK Runtime Manager

An original NKK-owned command-line host manager for an installed Android SDK Emulator and ADB. It does not contain or redistribute the Android Emulator, ADB or Android system images.

## Requirements

- Windows 10/11 x64 (initial target)
- Android SDK Command-line Tools / Platform Tools
- Android Emulator package
- An x86_64 AVD system image
- Windows Hypervisor Platform (WHPX) and CPU virtualization enabled for accelerated execution

Set `ANDROID_SDK_ROOT` to the Android SDK directory.

## Commands

- `doctor`: locate SDK tools and run emulator acceleration check
- `avds`: list configured Android Virtual Devices
- `devices`: list ADB-connected devices
- `wait <adb-serial>`: wait until the selected Android guest is ready
- `start <avd-name>`: start an AVD in the background with automatic acceleration and the boot animation disabled; normal AVD state persistence remains enabled
- `stop <adb-serial>`: stop an emulator
- `install <adb-serial> <apk-path>`: install an APK
- `launch <adb-serial> <package-name>`: launch the app's launcher activity
- `logcat <adb-serial>`: stream Android logs

This is an early host-control prototype, not yet the graphical DroidBox integration. It requires a user-installed SDK and does not fetch or redistribute Google SDK components. Users must accept the applicable Android SDK licence when installing those components.

## Security

Only connect to ADB devices the user explicitly selected. Do not expose the ADB server to untrusted networks. APKs are untrusted code; the Android guest is not a guarantee of security isolation.

## Initial test profile

For the first Windows proof of concept, create one x86_64 AVD using an official Android SDK system image. Start with a modest phone profile (for example, 2 CPU cores and 2048–3072 MB guest RAM) rather than a large tablet profile. These are starting test settings, not measured performance claims. Record host idle and guest-running memory/CPU before deciding whether the configuration is acceptable.

The official emulator documentation says Windows acceleration uses WHPX and that the system image must match the host CPU architecture. The manager's `doctor` command invokes `emulator -accel-check`; it does not enable Windows features or change firmware settings for the user.
