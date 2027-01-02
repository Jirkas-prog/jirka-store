# Windows package checks

Run these commands from the repository root with the .NET 8 SDK on Windows x64.

```powershell
dotnet run --project tests/Store.Windows.Checks -c Release
dotnet run --project tests/Store.Windows.Checks -c Release -- --downloads
dotnet run --project tests/Store.Windows.Checks -c Release -- --inspect "<folder with matching MSI files>"
dotnet run --project tests/Store.Windows.Checks -c Release -- --lifecycle
```

The default checks exercise the embedded catalog, publisher boundaries, version selection and install states in a temporary profile. The optional switches run separate checks.

- **--downloads** downloads the seven releases using the Store's installer code. It verifies checksums, runs the two official setup wrappers in extract-only mode and inspects all seven MSI databases. No product is installed.
- **--inspect** compares the installed products to the matching versioned MSI files in a local directory. Append an app ID such as `deskimo` to inspect just that product. It only reads Windows Installer registrations and package metadata.
- **--lifecycle** requires WiX 4 on PATH. It creates a temporary per-user product with a random family ID and a text payload. The Store's deployment code installs it, repairs a missing file, upgrades it, rejects a downgrade and removes it. No example app is launched. The test removes its own product in a finally block.

Run the Windows client's `--verify-ui <new-output-folder>` check to verify the catalog grid, Czech and English labels, contrast in both themes, system appearance, settings migration, filtering, card actions and details. It uses simulated installation states and a temporary profile. No real application is modified.

The navigation checks switch between sections, resize the grid and confirm that the previous app stays in view. Update checks cover mixed checkbox states, hidden matches, replacement versions, interrupted catalog checks and the offline view. The generated `selection-compact-cs.png` and `selection-en.png` previews use sample versions. No package is downloaded by the UI test.
