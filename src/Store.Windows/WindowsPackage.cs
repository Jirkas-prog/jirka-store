using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class Library
{
    partial void ReadWindowsState(StoreApp app, string source, bool test, ref Entry? entry)
    {
        if (WindowsPackage.Match(app, source) is not { } package) return;
        try
        {
            var installed = test ? null : package.Registered();
            entry = new(app, installed?.Version ?? "", installed != null && !File.Exists(package.Executable), true);
        }
        catch (IOException)
        {
            // Do not mistake ambiguous product registration for an uninstalled app.
            entry = new(app, "", true, true);
        }
    }
}

// Catalog links remain usable by older clients. Only these official, hash-checked
// releases can be managed. Neither a command line nor a local path comes from JSON.
internal sealed record WindowsPackage(string Id, string Name, string Folder, string UpgradeCode,
    string? Tray = null, string? Stop = null, bool Setup = false)
{
    static readonly WindowsPackage[] Products =
    [
        new("desktop-guardian", "Desktop Guardian", "DesktopGuardian", "{D4E57C17-409F-47D0-BF2E-FDFAB596DB65}", "/tray", "/stop"),
        new("laptop-power", "Laptop Power", "LaptopPower", "{CB492732-E2C1-457A-9040-404B8B7DF5A0}", "--tray", "--stop"),
        new("deskimo", "Deskimo", "Deskimo", "{7CFA84AD-08B9-440D-91AE-7B7B61962B95}", "--tray", "--stop"),
        new("diskrest", "DiskRest", "DiskRest", "{D3819577-FD05-4B44-8B66-9DE93CF49DF4}"),
        new("orca-bridge", "OrcaBridge", "OrcaBridge", "{F4C39CF2-AA9E-430D-9019-4BE2050FA40B}", Stop: "--stop", Setup: true),
        new("jirka-launcher", "Jirka Launcher", "StudioLink", "{FEA194BB-9CE6-4553-A3D6-BB94BCFB8F4A}"),
        new("webdeck", "WebDeck", "WebDeck", "{092E085C-4E58-47DB-9595-32861BB45552}", Setup: true)
    ];

    internal string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Folder);
    internal string Executable => Path.Combine(DirectoryPath, (Id == "orca-bridge" ? "OrcaBridgeManager" : Folder) + ".exe");
    internal string FileName(string version) => Setup ? $"{Folder}-Setup.exe" : $"{(Id == "jirka-launcher" ? "JirkaLauncher" : Folder)}-{version}-x64.msi";

    internal static WindowsPackage? Match(StoreApp app, string source)
    {
        if (source is not (CatalogIO.DesktopSource or "embedded") ||
            app.Kind != "link" || app.Category != "pc" || app.SourceRepo != app.Id ||
            app.Sha256 is not { Length: 64 } || !app.Sha256.All(Uri.IsHexDigit)) return null;
        var pkg = Array.Find(Products, p => p.Id == app.Id);
        if (pkg == null || !Version.TryParse(app.Version, out var v) || v.Build < 0 ||
            v.ToString(3) != app.Version) return null;
        var repo = "https://github.com/Jirkas-prog/" + pkg.Id;
        return app.Repository == repo && app.Url == $"{repo}/releases/download/v{app.Version}/{pkg.FileName(app.Version)}" &&
            app.EntryPoint == (pkg.Setup ? pkg.FileName(app.Version) : "") ? pkg : null;
    }

    internal static WindowsPackage Require(Entry entry, string source) =>
        entry.WindowsApp && Match(entry.App, source) is { } pkg ? pkg :
            throw new InvalidDataException(T("Tento balíček nelze spravovat.", "This package cannot be managed."));

    internal sealed record Registration(string Code, string Version);

    // The command accepts only an existing managed product and an exact catalog version.
    // It never takes a file, URL, command line or installation path from the caller.
    internal static bool MatchesUpdate(Entry entry, string version, string source) =>
        source == CatalogIO.DesktopSource && entry.WindowsApp && !entry.Broken &&
        entry.App.Version == version && entry.Update && Match(entry.App, source) != null;

    internal static async Task<int> UpdateInstalledAsync(Library library, string id, string version)
    {
        if (!Products.Any(p => p.Id == id) || !Version.TryParse(version, out var v) ||
            v.Build < 0 || v.ToString(3) != version) return 2;
        library.StartOffline();
        if (library.Custom || library.Source != CatalogIO.DesktopSource) return 3;
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await library.RefreshAsync(CatalogIO.DesktopSource, limit.Token);
        if (!library.LiveOfficialRefresh || library.UsedSavedEntries) return 3;
        var source = library.LoadedSource;
        var entry = library.Entries.SingleOrDefault(e => e.App.Id == id);
        if (entry == null || !MatchesUpdate(entry, version, source)) return 4;
        var package = Require(entry, source);
        bool restart = await package.InstallAsync(entry, source, _ => { }, limit.Token, () => { }, allowClose: false);
        if (restart) return 3010;
        library.Reread();
        return library.Entries.Any(e => e.App.Id == id && e.WindowsApp && e.CanUninstall &&
            e.Installed == version && !e.Update && !e.Broken) && File.Exists(package.Executable) ? 0 : 5;
    }

    internal Registration? Registered()
    {
        Registration? found = null;
        for (uint index = 0; ; index++)
        {
            StringBuilder code = new(39);
            uint result = MsiEnumRelatedProducts(UpgradeCode, 0, index, code);
            if (result == 259) return found; // ERROR_NO_MORE_ITEMS
            if (result != 0 || !Guid.TryParseExact(code.ToString(), "B", out _) || found != null)
                throw RegistrationError();
            string Field(string key)
            {
                StringBuilder value = new(512);
                uint length = (uint)value.Capacity;
                if (MsiGetProductInfo(code.ToString(), key, value, ref length) != 0) throw RegistrationError();
                return value.ToString();
            }
            var version = Field("VersionString");
            if (Field("InstalledProductName") != Name || Field("Publisher") != "Jirkas-prog" ||
                !Version.TryParse(version, out var parsed) || parsed.Build < 0) throw RegistrationError();
            found = new(code.ToString(), version);
        }
    }

    static IOException RegistrationError() => new(T("Nelze ověřit registraci aplikace ve Windows. Obnovte seznam nebo zkontrolujte Nainstalované aplikace.",
        "Cannot verify the Windows registration. Refresh the list or check Installed apps."));

    // Read the MSI database without starting an installer session or running custom actions.
    internal string VerifyMsi(string file, string version)
    {
        static void Check(uint error)
        {
            if (error != 0) throw new InvalidDataException(T("Nelze přečíst instalační balíček.", "Cannot read the installer package."));
        }
        Check(MsiOpenDatabase(file, IntPtr.Zero, out uint db));
        try
        {
            string Field(string name)
            {
                Check(MsiDatabaseOpenView(db, $"SELECT `Value` FROM `Property` WHERE `Property` = '{name}'", out uint view));
                try
                {
                    Check(MsiViewExecute(view, 0));
                    Check(MsiViewFetch(view, out uint row));
                    try
                    {
                        StringBuilder value = new(512);
                        uint length = (uint)value.Capacity;
                        Check(MsiRecordGetString(row, 1, value, ref length));
                        return value.ToString();
                    }
                    finally { MsiCloseHandle(row); }
                }
                finally { MsiCloseHandle(view); }
            }
            var code = Field("ProductCode");
            if (!Guid.TryParseExact(code, "B", out _) || Field("ProductName") != Name ||
                Field("Manufacturer") != "Jirkas-prog" || Field("ProductVersion") != version ||
                !UpgradeCode.Equals(Field("UpgradeCode"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("Instalátor neodpovídá vybrané aplikaci nebo verzi.", "The installer does not match the selected app or version."));
            return code;
        }
        finally { MsiCloseHandle(db); }
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    static extern uint MsiEnumRelatedProducts(string upgrade, uint reserved, uint index, StringBuilder code);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    static extern uint MsiGetProductInfo(string code, string property, StringBuilder value, ref uint length);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    static extern uint MsiOpenDatabase(string path, IntPtr mode, out uint db);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    static extern uint MsiDatabaseOpenView(uint db, string query, out uint view);
    [DllImport("msi.dll")]
    static extern uint MsiViewExecute(uint view, uint record);
    [DllImport("msi.dll")]
    static extern uint MsiViewFetch(uint view, out uint row);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)]
    static extern uint MsiRecordGetString(uint row, uint field, StringBuilder value, ref uint length);
    [DllImport("msi.dll")]
    static extern uint MsiCloseHandle(uint handle);

    static Process Start(string file, params string[] arguments)
    {
        var info = new ProcessStartInfo(file) {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(file)!
        };
        foreach (var arg in arguments) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException(T("Spuštění se nezdařilo.", "Could not start the process."));
    }

    internal Task<bool> InstallAsync(Entry entry, string source, Action<string> progress, CancellationToken ct, Action applying,
        Action<long,long>? bytesReceived = null, Func<Task>? beforeInstall = null, bool allowClose = true) =>
        WithInstallerAsync(entry, source, progress, ct, async file =>
        {
            if (beforeInstall != null) await beforeInstall();
            ct.ThrowIfCancellationRequested();
            applying();
            return await ChangeAsync(entry.Installed, entry.App.Version, file, progress, ct, allowClose);
        }, bytesReceived);

    internal async Task<bool> WithInstallerAsync(Entry entry, string source, Action<string> progress,
        CancellationToken ct, Func<string, Task<bool>> useInstaller, Action<long,long>? bytesReceived = null)
    {
        if (Require(entry, source) != this) throw RegistrationError();
        string version = entry.App.Version;
        var staging = Directory.CreateTempSubdirectory("JirkaStore-");
        string file = Path.Combine(staging.FullName, FileName(version));
        string msi = Setup ? Path.Combine(staging.FullName, Folder + ".msi") : file;
        try
        {
            await CatalogIO.DownloadAsync(entry.App, source, file, progress, ct, bytesReceived);
            // Keep the verified file locked against replacement through extraction.
            using var download = File.OpenRead(file);
            var digest = await System.Security.Cryptography.SHA256.HashDataAsync(download, ct);
            if (!Convert.ToHexString(digest).Equals(entry.App.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("Balíček se po stažení změnil.", "The download changed during verification."));
            if (Setup)
            {
                ct.ThrowIfCancellationRequested();
                using var extract = Start(file, "--extract", msi);
                await extract.WaitForExitAsync();
                if (extract.ExitCode != 0) throw new IOException(T("Rozbalení instalátoru selhalo.", "Could not unpack the installer."));
            }
            using var payload = File.OpenRead(msi);
            ct.ThrowIfCancellationRequested();
            return await useInstaller(msi);
        }
        finally
        {
            try { staging.Delete(true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal Task<bool> UninstallAsync(Entry entry, string source, Action<string> progress, CancellationToken ct)
    {
        if (!entry.CanUninstall || Require(entry, source) != this) throw RegistrationError();
        if (Id == "orca-bridge")
        {
            foreach (var name in new[] { "orca-slicer", "OrcaSlicer", "OrcaBridge" })
            {
                var active = Process.GetProcessesByName(name);
                foreach (var p in active) p.Dispose();
                if (active.Length > 0) throw new IOException(T("Dokončete tisk a zavřete OrcaSlicer i doplněk. Poté zopakujte odebrání.",
                    "Finish printing and close OrcaSlicer and the helper before uninstalling."));
            }
        }
        return ChangeAsync(entry.Installed, entry.App.Version, null, progress, ct);
    }

    // Only the Windows Installer registration may supply an uninstall product code.
    // Once the transaction starts, let Windows complete or roll it back.
    internal async Task<bool> ChangeAsync(string expected, string version, string? msi, Action<string> progress, CancellationToken ct, bool allowClose = true)
    {
        bool remove = msi == null;
        var current = Registered();
        if ((current?.Version ?? "") != expected || (remove && current == null)) throw RegistrationError();
        string code = remove ? current!.Code : VerifyMsi(msi!, version);
        bool repair = !remove && current != null && CatalogIO.ParseVersion(version) == CatalogIO.ParseVersion(expected);
        if (!remove && current != null && (CatalogIO.IsNewer(expected, version) ||
            (repair && !code.Equals(current.Code, StringComparison.OrdinalIgnoreCase)))) throw RegistrationError();
        ct.ThrowIfCancellationRequested();
        progress(remove ? T("Odebírám…", "Uninstalling…") :
            repair ? T("Opravuji…", "Repairing…") : T("Instaluji…", "Installing…"));
        bool resume = false;
        try
        {
            if (current != null && File.Exists(Executable))
                resume = await CloseAppAsync(expected, allowClose);
            ct.ThrowIfCancellationRequested();
            if (Registered() != current) throw RegistrationError();
            List<string> args = [remove ? "/x" : "/i", msi ?? code, "/qn", "/norestart", "MSIRESTARTMANAGERCONTROL=Disable"];
            if (repair) args.AddRange(["REINSTALL=ALL", "REINSTALLMODE=vomus"]);
            using var installation = Start(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), args.ToArray());
            await installation.WaitForExitAsync();
            int exit = installation.ExitCode;
            if (exit == 1618) throw new IOException(T("Probíhá jiná instalace. Zkuste to za chvíli.", "Another installation is in progress. Try again shortly."));
            if (exit != 0 && exit != 3010)
                throw new IOException(T($"Windows změnu nedokončil (kód {exit}). Zavřete aplikaci a zkuste to znovu.",
                    $"Windows could not complete the change (code {exit}). Close the application and try again."));
            var after = Registered();
            if (remove ? after != null : after == null || !after.Code.Equals(code, StringComparison.OrdinalIgnoreCase) ||
                after.Version != version || (exit == 0 && !File.Exists(Executable))) throw RegistrationError();
            if (remove || exit == 3010) resume = false;
            return exit == 3010;
        }
        finally
        {
            if (resume && File.Exists(Executable))
            {
                using var restarted = Tray == null ? Start(Executable) : Start(Executable, Tray);
            }
        }
    }

    async Task<bool> CloseAppAsync(string version, bool allowClose)
    {
        if (Id == "diskrest")
        {
            var helpers = Process.GetProcessesByName("diskrest-action");
            foreach (var helper in helpers) helper.Dispose();
            if (helpers.Length > 0) throw new IOException(T("Počkejte na dokončení operace s diskem.", "Wait for the disk operation to finish."));
        }
        // Only ask this application's own instance to exit. Never kill a process tree.
        var candidates = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Executable));
        try
        {
            if ((!allowClose || Id == "diskrest") && candidates.Length > 0)
                throw new IOException(T("Nejprve zavřete aplikaci a zkuste to znovu.", "Close the app first and try again."));
            var running = candidates.Where(p =>
            {
                try { return p.MainModule?.FileName?.Equals(Executable, StringComparison.OrdinalIgnoreCase) == true; }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
            }).ToArray();
            if (running.Length == 0) return false;
            if (Id == "jirka-launcher")
                throw new IOException(T("Nejprve zavřete Jirka Launcher a dokončete spravované relace.",
                    "Close Jirka Launcher and finish managed sessions first."));
            if (Id == "laptop-power" && CatalogIO.IsNewer("2.5.0", version))
                throw new IOException(T("Před ukončením staré verze exportujte graf do CSV a ukončete měření.",
                    "Export the chart to CSV and exit the old monitor before continuing."));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (Stop != null)
            {
                using var request = Start(Executable, Stop);
                await request.WaitForExitAsync(timeout.Token);
            }
            else
            {
                foreach (var p in running)
                    if (!p.HasExited && p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow();
            }
            await Task.WhenAll(running.Select(p => p.WaitForExitAsync(timeout.Token)));
            return true;
        }
        catch (OperationCanceledException)
        {
            throw new IOException(T("Aplikace stále běží. Zavřete ji a zkuste to znovu.", "The app is still running. Close it and try again."));
        }
        finally { foreach (var p in candidates) p.Dispose(); }
    }
}
