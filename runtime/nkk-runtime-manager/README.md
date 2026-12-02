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
- `start <avd-name>`: start an AVD
- `stop <adb-serial>`: stop an emulator
- `install <adb-serial> <apk-path>`: install an APK
- `launch <adb-serial> <package-name>`: launch the app's launcher activity
- `logcat <adb-serial>`: stream Android logs

This is an early host-control prototype, not yet the graphical DroidBox integration. It requires a user-installed SDK and does not fetch or redistribute Google SDK components. Users must accept the applicable Android SDK licence when installing those components.

## Security

Only connect to ADB devices the user explicitly selected. Do not expose the ADB server to untrusted networks. APKs are untrusted code; the Android guest is not a guarantee of security isolation.
