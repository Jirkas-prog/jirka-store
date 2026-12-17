# Jirka Store

[Česky](README.cs.md) · [Choose your device](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/store.md) · [Releases](https://github.com/Jirkas-prog/jirka-store/releases) · [Browse the catalog](catalog/desktop.json)

Browse desktop apps, Home Assistant add-ons, Android packages and ESP32 tools on Windows, Linux and macOS. On phones and tablets, the Store lists Android apps only.

On first launch, choose **English** or **Čeština**, then [pick a layout](docs/previews/welcome.png). After an upgrade, the Store asks for a language if you haven’t saved one yet. Change either choice in **Settings** on any device. Your favorites stay saved.

## On desktop

| [Dock · Dok](docs/previews/windows.png) | [Workspace · Pracovní stůl](docs/previews/desk.png) |
| --- | --- |
| [![Dock with platform filters, app icons and a favorites bar](docs/previews/windows.png)](docs/previews/windows.png) | [![Workspace with categories, a list of apps and a preview pane](docs/previews/desk.png)](docs/previews/desk.png) |
| Pin favorites with the heart, switch pages with the arrow keys and choose one of three wallpapers. | Select a platform on the left. Move through the list with the arrow keys to see details on the right. |

Press **Ctrl+K** or **⌘K** to search, **Esc** to go back and **F5** to refresh. You can search Czech words without accents.

## On phones and tablets

Jirka Store 1.0.6 for Android offers a **Dock** with app icons and a **Workspace** with a list. A local WebView displays the interface. Native Android code downloads and verifies APKs. Look for a white shopping bag on a purple background. The icon adapts to your launcher and can use system colors when themed icons are enabled.

Use the same **universal APK** on ARM and Intel devices, both 32-bit and 64-bit. This release fixes an Android package alignment error. If a previous download failed, download the file again and open the new copy. Keep your existing installation and settings. The interface needs a working, up-to-date Android System WebView.

Open **Settings → Swipe animations** in Dock or Workspace. Choose **Flow**, **Cards**, **Cube** or **Wave**. Drag back to cancel a page turn or grab a page while it is moving. Android’s reduced motion setting pauses animations without clearing your choice.

When you return from the installer, the Store checks the installed version. If you cancel, you can try again from the app card. You can change the language and layout in **Settings**.

[![Jirka Store for Android in Dock and Workspace views](docs/previews/android-views.jpg)](docs/previews/android-views.jpg)

## Download and run

The desktop packages include the .NET runtime, an offline catalog and previews. Close any older version before starting the new one. Check the [desktop SHA-256 sums](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/SHA256SUMS.txt) before opening a file.

| Device | Download | First launch |
| --- | --- | --- |
| Windows 10 or 11 x64 | [EXE 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore.exe) · [ZIP with instructions](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Windows-2.3.0.zip) | Extract the ZIP if needed and run `JirkaStore.exe`. |
| Linux x64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-x64-2.3.0.tar.gz) | Extract the archive and run `./bin/JirkaStore` from its directory. |
| Linux ARM64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-arm64-2.3.0.tar.gz) | Use the same command on ARM64. |
| Mac with Apple silicon | [ARM64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-arm64-2.3.0.zip) | Unzip and open `Jirka Store.app`. |
| Mac with Intel | [x64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-x64-2.3.0.zip) | Unzip and open `Jirka Store.app`. |
| Android 7.0+ phone or tablet | [Signed APK 1.0.6](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/JirkaStore-Android-1.0.6.apk) · [SHA-256](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/SHA256SUMS.txt) | Both devices use the same APK. Open the file and confirm installation in Android. |

> Both Mac builds use ad hoc signatures. They lack Apple Developer ID signing and notarization, so macOS may block them.

## Installation and updates

- **Windows** manages portable apps such as WorkFlow Media and CoolTakt. It checks the SHA-256 before activating a version. The old folder stays on disk. Files saved next to an EXE do not automatically move to the new version. The Immich Expander installer is saved for you to run separately.
- **Linux and macOS** can save and verify Windows and Android packages for transfer. They do not run Windows installers. The downloads library can offer a newer file for a previous download.
- **Home Assistant** handles its own installations and updates. [Add the repository](https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=https%3A%2F%2Fgithub.com%2FJirkas-prog%2Fhome-assistant-addons) once, open the desired add-on and confirm in Home Assistant. [See the O-Leaf detail screen](docs/previews/oleaf.png). ESP32 web installers require a browser with Web Serial support.
- **Desktop Store updates** require one confirmation starting with version 2.2.0. The Store downloads the exact build for your platform, checks its size and SHA-256 against the stable GitHub release, then starts the new version before closing the original window. If startup fails, it attempts to restore the previous copy. Choose **Later** to defer and return to the offer under **Updates**. The installation folder must be writable. Upgrading from 2.1 or earlier requires one manual download.
- **Android** automatically offers Store updates starting with 1.0.2. It verifies the APK against the published SHA-256, then checks that the package ID and signing identity match the installed app and the version code is higher. Android may require permission to install from this source, system confirmation and a tap on **Open** afterwards. On 1.0.1, update from the Jirka Store card.

## How the live GitHub index works

With the default source, [GitHubIndex](src/Store.Core/GitHubIndex.cs) discovers public repositories owned by `Jirkas-prog` without a login. It skips forks, archives and the profile repository. It reads **one `jirka-store.json` at the root of each default branch**. One manifest can describe multiple apps. A repository with no manifest is skipped. A release alone does not create an entry.

The Store refreshes at startup and roughly every 30 minutes while open. Android checks while in the foreground. The last valid cache and the bundled [snapshot](catalog/desktop.json) support offline browsing. The [compatibility catalog](catalog/catalog.json) serves older clients. A failed request or invalid manifest can retain a project's previous entries. A missing manifest (HTTP 404) removes that project from a successful index refresh. An older version cannot replace a newer catalog entry. A custom source is loaded directly, outside discovery. Only use sources you trust. A checksum confirms a match with the catalog supplied by that source.

### Publish a listing

Use the [Store manifest](jirka-store.json), [WorkFlow Media](https://github.com/Jirkas-prog/workflow-media/blob/main/jirka-store.json), [Home Assistant add-ons](https://github.com/Jirkas-prog/home-assistant-addons/blob/main/jirka-store.json) or [Termux Zephyr](https://github.com/Jirkas-prog/termux-zephyr-android/blob/main/jirka-store.json) as a template. Keep the required Czech `name` and `description`. Add English text in `nameEn` and `descriptionEn` on the same entry. Both languages share one ID, version and set of links.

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
      "description": "Přidejte do FreeCADu pás karet, strom modelu a časovou osu. Doplněk vyžaduje samostatnou instalaci FreeCADu.",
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

On Windows, run the following in PowerShell. WinForms builds to `dist/windows-v2/`. The packaging tools produce desktop archives and checksums. Unix packaging also needs Python 3.9+ and network access on the first run.

```powershell
./build.ps1 -WindowsRuntime 8.0.34
./tools/Package-Launchers.ps1
./tools/Package-Unix.ps1
./tools/Package-Unix.ps1 -VerifyOnly
```

For Android, install the .NET 10 Android workload, Android SDK 36 and JDK 21, then run `./build.ps1 -Android` on Windows. The signing tool can create a new development key. Updates to an installed build require its original signing identity. Keep signing material out of version control.

[Icon licenses](src/Store.Windows/DockAssets/NOTICE.txt) · [More projects](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/catalog.md)
