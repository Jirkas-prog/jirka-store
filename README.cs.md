# Jirka Hub

[Choose your device](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/store.md) · [Releases](https://github.com/Jirkas-prog/jirka-store/releases) · [Browse the catalog](catalog/desktop.json)

**[Install Jirka Hub 2.8.8 for Windows x64](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/JirkaHub-Setup.exe)** · [Portable EXE](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/JirkaStore.exe) · [SHA-256](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/SHA256SUMS.txt)

Jirka Hub is the new name for Jirka Store on Windows. The app keeps the same data folder and executable name to preserve your favorites and preferences. Browse the Windows catalog in English or Czech and manage supported apps from their cards. The interface follows your system theme by default.

![Adding a desktop shortcut from an installed app](docs/previews/windows-shortcut.png)

The previews use sample applications and version numbers. Linux, macOS and Android downloads still use the Jirka Store name.

On Windows the Store opens **Apps** in Czech or English based on your system language. Existing language, favorites and scale preferences carry over. Open **Settings** with the gear or **Ctrl+,**.

## Install on Windows

Run **JirkaHub-Setup.exe** on Windows 10 or 11 x64. Open **Jirka Hub** from Start. Run a newer setup over the existing installation to upgrade. Use **Settings → Apps → Installed apps → Jirka Hub → Uninstall** to remove the program. The uninstaller leaves the library and preferences in place. The separate JirkaStore.exe is the portable program.

For a local build, put NSIS 3 on PATH and run `.\build.ps1 -Setup` with the desktop SDK configured. The installer, portable executable and checksums are in `dist/windows-v2`. Use `/S` for a silent installation or removal.

## App icon

The [Lagoon artwork](assets/store-mark.png) is the source for Windows icons and catalog tiles. The [vector version](assets/store-mark.svg) approximates the gradients for other uses. To rebuild platform sizes run tools/Make-Icon.ps1 with Node.js and sharp 0.34.5.

## On desktop

### Windows 2.8.8

Choose **Install** on the [Deskimo](https://github.com/Jirkas-prog/deskimo) card or **⋯ → Uninstall** to remove it. Hub recognizes existing installations and verifies the official Windows package before installing. Wait for any USB transfer to finish first. Removing the app preserves pairing, designs and the firmware on your MIMO.

Install and update [DiskRest](https://github.com/Jirkas-prog/diskrest) from its card. Finish any disk operations and choose Exit from the DiskRest tray menu first. Updating the app does not disconnect drives.

To update one closed, already installed app from the official live catalog, run `JirkaStore.exe --update-app diskrest 0.3.1` with the exact current release. This uses the same package and registration checks as the app card. It will not start a fresh installation, repair, downgrade or close a running application. Exit code 0 means the new registration was verified. Code 2 indicates invalid arguments, 3 requires a fresh official catalog, 4 means no matching upgrade, 5 indicates a failed post-install check, 3010 requests a restart and 1 indicates another error.

Open **⋯ → Add desktop shortcut** on an installed app's [card](docs/previews/windows-shortcut.png). The shortcut opens the app with its own icon and the same options as **Open**. The command also works on the Jirka Hub card. Repeating it keeps the existing shortcut. If a different shortcut uses the same name, Hub leaves it untouched.

Open **Settings → Check Hub for updates** or choose **Check for updates** on the Jirka Hub card. With the default catalog, Hub also checks the latest stable Windows release when it starts and during periodic refreshes. The release check can succeed even when the catalog is unavailable. A custom catalog cannot supply a Hub update.

Choose **Update and restart** to download and verify the release. Hub rejects downgrades and keeps the previous executable until the replacement confirms startup. Choose **Later** to defer the update. The check runs only while the app is open.

To test the handoff on Windows with .NET 8, run `.\tests\Store.Update.Checks\run.ps1`. Two disposable executables in a new temporary directory exercise downgrade rejection, failed startup, rollback and successful restart. Add `-Live` to also look up the latest release metadata without installing a public build.

[![Windows catalog in dark mode with sample installation states](docs/previews/windows-dark.png)](docs/previews/windows-dark.png)

[See the light theme](docs/previews/windows-light.png) · [See the Installed tab](docs/previews/windows-apps.png)

- **Apps**, **Installed** and **Favorites** use the same grid. Each section remembers its search, app type and reading position until the Store closes. Select **All types** to narrow results to managed apps, portable apps, installers or links. Counts follow the search. Click **×** beside the type to clear just that filter. The default order puts managed Windows apps first.
- Use the heart on a card to save or remove a favorite. Select an icon or title for the full description and preview. Right-click a card, choose **…** or press **Shift+F10** on a selected card to manage favorites, open the project or manage an installed app.
- Use **Ctrl+1** for Apps, **Ctrl+2** for Installed, **Ctrl+3** for Favorites and **Ctrl+4** for Updates. The filters stay in view when you scroll.
- Press **Ctrl+K** to search by Czech or English name in either language, with or without accents. Search also matches short descriptions and version numbers. Use the arrow keys to select a card, **Enter** for details, **Esc** to go back and **F5** to refresh. If a search in Installed or Favorites returns no results, choose **Search all apps** to try the same words in the full catalog.

#### Choose which apps to update

Open the bell and [check the cards you want to update](docs/previews/windows-selection.png). The control at the top selects or clears all matching cards. The batch button shows the number of apps it will update. Hidden results are excluded. Individual **Open** and **Update to** buttons still work even on unchecked cards. After a manual selection, a new package version needs to be selected again. The Store itself updates separately.

When the Store relies on saved entries, an empty list cannot confirm that every app is current. Choose **Check again** to refresh. You can open apps while the catalog refreshes. Starting an installation takes priority over that check. The [download indicator](docs/previews/windows-progress.png) shows transferred bytes and a percentage when the server supplies the file size. Verification and installation appear as separate steps. Once Windows takes over, let the installation finish.

### Linux and macOS 2.3.0

Choose Dock or Workspace in Settings. Press **Ctrl+K** or **⌘K** to search and **F5** to refresh.

## On phones and tablets

Jirka Store 1.0.6 for Android offers a **Dock** with app icons and a **Workspace** with a list. A local WebView displays the interface. Native Android code downloads and verifies APKs. Look for a white shopping bag on a purple background. The icon adapts to your launcher and can use system colors when themed icons are enabled.

Use the same **universal APK** on ARM and Intel devices, both 32-bit and 64-bit. This release fixes an Android package alignment error. If a previous download failed, download the file again and open the new copy. Keep your existing installation and settings. The interface needs a working, up-to-date Android System WebView.

Open **Settings → Swipe animations** in Dock or Workspace. Choose **Flow**, **Cards**, **Cube** or **Wave**. Drag back to cancel a page turn or grab a page while it is moving. Android’s reduced motion setting pauses animations without clearing your choice.

When you return from the installer, the Store checks the installed version. If you cancel, you can try again from the app card. You can change the language and layout in **Settings**.

[![Jirka Store for Android in Dock and Workspace views](docs/previews/android-views.jpg)](docs/previews/android-views.jpg)

## Download and run

The desktop packages include the .NET runtime, an offline catalog and previews. Close any older version before starting the new one. Check the [Windows SHA-256 sums](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/SHA256SUMS.txt) or the [Linux and macOS checksums](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/SHA256SUMS.txt) before opening a file.

| Device | Download | First launch |
| --- | --- | --- |
| Windows 10 or 11 x64 | [Setup 2.8.8](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/JirkaHub-Setup.exe) · [Portable EXE](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/JirkaStore.exe) · [ZIP](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.8.8/JirkaStore-Windows-2.8.8.zip) | Run **JirkaHub-Setup.exe** to install or upgrade. |
| Linux x64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-x64-2.3.0.tar.gz) | Extract the archive and run `./bin/JirkaStore` from its directory. |
| Linux ARM64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-arm64-2.3.0.tar.gz) | Use the same command on ARM64. |
| Mac with Apple silicon | [ARM64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-arm64-2.3.0.zip) | Unzip and open `Jirka Store.app`. |
| Mac with Intel | [x64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-x64-2.3.0.zip) | Unzip and open `Jirka Store.app`. |
| Android 7.0+ phone or tablet | [Signed APK 1.0.6](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/JirkaStore-Android-1.0.6.apk) · [SHA-256](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/SHA256SUMS.txt) | Both devices use the same APK. Open the file and confirm installation in Android. |

> Both Mac builds use ad hoc signatures. They lack Apple Developer ID signing and notarization, so macOS may block them.

## Manage Windows apps in Jirka Hub 2.8

Select **DiskRest**, **Jirka Launcher**, **Desktop Guardian**, **Laptop Power**, **WebDeck** or **OrcaBridge** in the official Windows catalog. Click **Install** once. The Store downloads the release, verifies its SHA-256 and checks the product family, publisher and version before handing it to Windows. There is no separate setup wizard. Windows may still require system approval.

Open **Installed**. The Store recognizes existing Windows installations automatically. Use **Open**, **Update** or **Repair** on a card. Choose **… → Uninstall** or use **Uninstall** in the details panel. Removal starts immediately. Your settings, measurements and website projects stay on disk. To reinstall, return to **Apps** and choose **Install**.

![The Installed tab with a pending Windows app update](docs/previews/windows-apps.png)

- **Desktop Guardian and Laptop Power** return to the tray if they were running during an update. Export the graph before exiting Laptop Power 2.4 or earlier.
- **Jirka Launcher** requires the manager and managed sessions to be closed before updating.
- **WebDeck** stops local previews when it closes. Restart the sites you want to use after updating.
- **OrcaBridge** updates the manager separately from the plugin. Uninstalling removes the managed plugin too. Finish printing and close OrcaSlicer before removal.
- Custom catalogs and unrelated download links cannot invoke these Windows installation actions.

## Installation and updates

- **Windows** installs official apps from their cards. Select **Install** or **Update to**. Each card shows [download and installation progress](docs/previews/windows-queue.png). Pause or resume a transfer, cancel a download, or remove a waiting app. One package can download while the previous one installs. Closing Hub cancels pending transfers and lets the active installation finish.
- **Registered apps** use Windows Installer in the background. Hub verifies the download, checks the product identity, and confirms the installed version. Apps may restart during an update. Select **… → Uninstall** to remove an app.
- **Library apps** include WorkFlow Media, CoolTakt and Immich Expander. Hub verifies the package and activates it in your local library. For Immich Expander, Hub reads the bundled encoder from the official EXE without running the setup wizard or enabling automatic startup. Choose **Open** to pair your computer with Home Assistant. **Uninstall** removes the active package and keeps user files. Older versions stay in their own folders. Files saved next to an EXE do not automatically move during an update.
- **Linux and macOS** open the publisher's link for each app. For example, Immich Expander links to its release page. **Downloads** appears when the catalog offers a ZIP for your system with a SHA-256 checksum. The Store verifies the file before saving it. You decide when to open it.
- **Home Assistant and ESP32** listings remain in the shared index for their respective tools. [Add the Home Assistant repository](https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=https%3A%2F%2Fgithub.com%2FJirkas-prog%2Fhome-assistant-addons) and confirm installations in Home Assistant. ESP32 web installers require a browser with Web Serial support.
- **Desktop Store updates** require one confirmation starting with version 2.2.0. The Store downloads the exact build for your platform, checks its size and SHA-256 against the stable GitHub release, then starts the new version before closing the original window. If startup fails, it attempts to restore the previous copy. Choose **Later** to defer and return to the offer under **Updates**. The installation folder must be writable. Upgrading from 2.1 or earlier requires one manual download.
- **Android** automatically offers Store updates starting with 1.0.2. It verifies the APK against the published SHA-256, then checks that the package ID and signing identity match the installed app and the version code is higher. Android may require permission to install from this source, system confirmation and a tap on **Open** afterwards. On 1.0.1, update from the Jirka Store card.

## How the live GitHub index works

With the default source, [GitHubIndex](src/Store.Core/GitHubIndex.cs) discovers public repositories owned by `Jirkas-prog` without a login. It skips forks, archives and the profile repository. It reads **one `jirka-store.json` at the root of each default branch**. One manifest can describe multiple apps. A repository with no manifest is skipped. A release alone does not create an entry.

On Windows, the [build target](src/Store.Catalog.targets) selects the offline catalog and artwork for the Windows package. [ClientCatalog](src/Store.Core/ClientCatalog.cs) applies the same platform rule to downloaded listings, custom sources and old caches. Use `pc` for Windows, `linux` for Linux, `macos` for Mac and `android` for Android. For an app available on several systems, publish a separate entry with its own ID and release link for each system.

The Store refreshes at startup and roughly every 30 minutes while open. Android checks while in the foreground. The last valid cache and the bundled [snapshot](catalog/desktop.json) support offline browsing. The [compatibility catalog](catalog/catalog.json) serves older clients. A failed request or invalid manifest can retain a project's previous entries. A missing manifest (HTTP 404) removes that project from a successful index refresh. An older version cannot replace a newer catalog entry. A custom source is loaded directly, outside discovery. Only use sources you trust. A checksum confirms a match with the catalog supplied by that source.

### Publish a listing

Use the [Store manifest](jirka-store.json), [WorkFlow Media](https://github.com/Jirkas-prog/workflow-media/blob/main/jirka-store.json), [Home Assistant add-ons](https://github.com/Jirkas-prog/home-assistant-addons/blob/main/jirka-store.json) or [Termux Zephyr](https://github.com/Jirkas-prog/termux-zephyr-android/blob/main/jirka-store.json) as a template. Keep the required Czech `name` and `description`. Add English text in `nameEn` and `descriptionEn` on the same entry. Both languages share one ID, version and set of links. Replace the placeholder in `description` with the Czech text before publishing.

```json
{
  "schemaVersion": 1,
  "apps": [
    {
      "id": "freecad-fusion",
      "name": "FreeCAD Fusion",
      "nameEn": "FreeCAD Fusion",
      "category": "pc",
      "version": "0.21.0",
      "kind": "link",
      "description": "<Czech translation of descriptionEn>",
      "descriptionEn": "Add a ribbon, a model tree and a timeline to an existing FreeCAD installation.",
      "repository": "https://github.com/Jirkas-prog/freecad-fusion",
      "installUrl": "https://github.com/Jirkas-prog/freecad-fusion#readme",
      "iconUrl": "https://raw.githubusercontent.com/Jirkas-prog/freecad-fusion/main/store/freecad-fusion/icon.png",
      "screenshotUrl": "https://raw.githubusercontent.com/Jirkas-prog/freecad-fusion/main/store/freecad-fusion/preview.jpg"
    }
  ]
}
```

1. Keep `schemaVersion` at 1 and include 1–200 entries in `apps` within 512 KiB. Choose a stable, globally unique ID matching `^[a-z][a-z0-9-]{0,63}$`. Use a numeric version such as `1.2.3`. Leave `sourceRepo` to the indexer.
2. Use `pc`, `linux`, `macos`, `android`, `homeassistant`, `esp32`, `web` or `other`. Each published product needs a description, its repository URL and raw HTTPS links to a PNG icon and JPEG preview in that repository. Limit each image to 3 MiB, 4096 pixels per side and 10 megapixels. Image caching uses the URL and version. Change one when replacing artwork. Drafts may omit images. The Store's ESPHome Web entry is a dedicated exception for an external project.
3. For `portable-zip`, `portable-exe` and `apk`, publish the file in the same repository's GitHub Releases first. Set `url` to the exact versioned asset and `sha256` to its 64 hexadecimal digits. The download limit is 1 GiB. Portable Windows packages require a relative EXE `entryPoint`. APKs require `packageName` and a positive, increasing `versionCode`. Use `ha-addon` in the shared add-on repository with a My Home Assistant `installUrl`, or `esp-web` for the ESP32 web installer.
4. Validate the catalog shape with [CatalogIO](src/Store.Core/Catalog.cs) and the ownership and asset rules with `GitHubIndex.ReadManifest(repo, bytes)`. Check the image and release URLs without signing in. The [index tests](tests/Store.Checks/IndexChecks.cs) use local fixtures.

[Craft Hub and its editors](https://github.com/Jirkas-prog/artcraft_android/blob/main/jirka-store.json) have a specific exception for APKs hosted outside Releases. They use `https://raw.githubusercontent.com/Jirkas-prog/artcraft_android/main/apk/<name>-<versionCode>.apk` and still require SHA-256 checksums.

In a clone named `jirka-store`, run `dotnet run --project tools/Store.Index -c Release -- check .` to validate the manifest and local images. Replace the dot with another checkout path to check that project. Its directory name must match the repository name.

## Build and test

Use the .NET 8 SDK. Run the core checks from the repository root. The optional second command runs Avalonia's offline UI checks and writes screenshots into a new directory.

```sh
dotnet run --project tests/Store.Checks -c Release -- catalog/desktop.json catalog/catalog.json
dotnet run --project src/Store.Unix -c Release -- --verify-ui ./qa-desktop
```

To run the Windows client from source, use `dotnet run --project src/Store.Windows -c Release`. For an offline UI check, run `dotnet run --project src/Store.Windows -c Release -- --verify-ui ./qa-windows` with a new output directory. See [Windows package checks](tests/Store.Windows.Checks/README.md) for deployment tests.

On Windows, run the following in PowerShell. WinForms builds to `dist/windows-v2/`. The packaging tools produce desktop archives and checksums. Unix packaging also needs Python 3.9+ and network access on the first run.

```powershell
./build.ps1 -WindowsRuntime 8.0.34
./tools/Package-Launchers.ps1
./tools/Package-Unix.ps1
./tools/Package-Unix.ps1 -VerifyOnly
```


For Android, install the .NET 10 Android workload, Android SDK 36 and JDK 21, then run `./build.ps1 -Android` on Windows. The signing tool can create a new development key. Updates to an installed build require its original signing identity. Keep signing material out of version control.

[Icon licenses](src/Store.Windows/DockAssets/NOTICE.txt) · [More projects](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/catalog.md)
