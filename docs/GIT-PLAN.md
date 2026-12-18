# Repository and catalog layout

The agreed structure gives **each project its own repository**. Both launchers share a public catalog in **jirka-store**. Other projects are published individually. The 48 working directories stay separate and existing commit histories remain intact.

| Area | Repository | Notes at the time of planning |
| --- | --- | --- |
| Launchers and catalog | `Jirkas-prog/jirka-store` | New public repository for the shared catalog and launchers. |
| Android / Zephyr | `Jirkas-prog/termux-zephyr-android` | Existing release 1.0.2 connected to the catalog. |
| Android / FreeCAD | `Jirkas-prog/freecad-android` | Existing alpha release connected to the catalog. |
| HAOS / MyBrowser and Fakturocel | `Jirkas-prog/home-assistant-addons` | Keep both in the same native Home Assistant add-on repository. |
| ESP32-S3 Tasks | — | Local project without a public link. |
| PC / WiFi Scope | Proposed `Jirkas-prog/wifi-scope` | A working local ZIP was available. A dedicated repository had yet to be created. |
| Other projects | Listed in `local/PROJECTS.md` | Review automatically suggested names and categories for accuracy. |

## Guidelines

1. Leave local sequence numbers such as `44_…` out of new repository names. Use stable names such as `wifi-scope` and `esp-termostat`.
2. Keep the PC, Android, ESP32 and HAOS categories in `projects/index.json` and the catalog. GitHub does not provide folders for grouping repositories. Topics such as `jirka-app`, `windows`, `android`, `esp32` and `home-assistant` can help people find them.
3. Preserve existing repository names, URLs and commit histories. Keep third-party clones separate from original projects and exclude them from automatic migration.
4. Commit source code and configuration with secrets removed. Publish builds in Releases. Keep developer keys, tokens and local state private.
5. Give each release a permanent URL, version, SHA-256 checksum and specific target platform. Update the catalog only after the package is available.
6. Check project dependencies before moving any existing working directory. Sharing a catalog does not require moving directories.

## Adding more projects

Both launchers can read the public catalog without signing in. Private projects can remain private, but distributing their binaries requires a public download channel or future support for authentication. The local WiFi Scope package was excluded from the public launcher release.

This preparation left all existing GitHub repositories in place with their original names and histories. Add other projects individually after deciding the scope and visibility of each one.
