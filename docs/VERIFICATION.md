# Verification report — October 21, 2026

## Windows 1.1.0 — ArtCraft Launcher fork

- The source came from a clean local clone of `storytold/craft-launcher` at commit `6e7a122866591c067344687c45c92f735a1d189b`. The imported source and licenses are in `launcher/`. See `launcher/FORK.md` for the changes.
- Tests exercised the actual egui layout in 14 combinations of window size, display scale and light or dark theme. Sizes ranged from 520 × 360 to 1390 × 900 and included 150% scaling. Checks covered the bounds of filters, navigation, cards, long text and buttons. Narrow views scroll vertically, and the table has its own horizontal scrollbar.
- Three UI tests passed, covering filtering, search, the table and confirming or canceling an installation. Images from the egui renderer were also reviewed for the grid, table and light theme.
- All 27 Store.Core checks passed, including updates, retaining the previous version, rejecting downgrades, verifying SHA-256, checking ZIP paths and canceling operations.
- The built Store.Host executable passed tests for JSON communication, installing the local WiFi Scope package into a temporary profile, rejecting the same version, keeping the catalog after a source error, rejecting an invalid command and shutting down cleanly.
- The original Rust core passed 26 tests. One upstream test that requires an external fixture was marked as ignored.
- The final Rust release and separate installation service were built. The Windows ZIP contains only the public catalog, executable, engine, README and licenses. Its size is 38,003,466 bytes and its SHA-256 is `4e5e13497d416167f8987ca62e54fd262847f83dcd8cd94f49cc161e86b3a6da`.
- The final executable started successfully. Computer Use reported `window is minimized` and could not capture the live desktop window. Visual verification therefore relied on the egui renderer.
- This Windows release left Android, physical ESP32 devices and Home Assistant unchanged. The Android APK remained at version 1.0.0.

## Original 1.0.0 release

- A self-contained Windows x64 executable with the runtime included built with no compilation errors or warnings. The `--screenshot` mode verified that the actual WinForms window opened and rendered.
- The Android 9+ APK built with no compilation errors or warnings. Android `apksigner verify` confirmed the dedicated RSA signing identity `CN=Jirka Store`.
- The shared core passed 26 regression checks covering parsing, installation, updates, retaining the previous version, rejecting downgrades, checksums, ZIP path traversal, a missing executable, cancellation and preserving an existing download destination. The actual catalog also passed validation.
- An integration test downloaded the existing Zephyr APK from GitHub Releases and verified its SHA-256. Android `aapt` also checked the actual APK's `packageName` and `versionCode=10002`.
- Another integration test installed the local WiFi Scope package into a temporary directory, checked that the declared executable existed and cleaned up only that test directory. It left the user's regular installation untouched.
- The inventory counted 48 local project directories and 9 Git repositories after excluding research clones, dependencies and version archives. The full inventory stays in the ignored `local` directory.

No Android phone was connected and no emulator was running. The `adb devices` command returned an empty list, so interaction with the Android system installer remained untested on a device. No firmware was installed on a physical ESP32, and no Home Assistant configuration was changed. The links hand those operations to the corresponding native tools.

The central public repository is `Jirkas-prog/jirka-store`. Other projects stay in their own repositories. The public launcher release contains only its executable, APK and catalog. The WiFi Scope package remained local.

The [1.0.0 trial release](https://github.com/Jirkas-prog/jirka-store/releases/tag/v1.0.0) was published. The actual client loaded the public catalog without authentication and validated it. The SHA-256 checksums returned by GitHub Releases for both packages matched the local files. The first [GitHub Actions build and regression checks](https://github.com/Jirkas-prog/jirka-store/actions/runs/39646457704) passed.
