using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

using static Jirka.Store.StoreText;

namespace Jirka.Store;

public sealed record InstalledApp(string Version, string Directory, string EntryPoint)
{
    public Dictionary<string, string>? PackageFiles { get; init; }
}

public sealed class PortableInstaller(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    string AppRoot(string id) => CatalogIO.Inside(Root, CatalogIO.SafeRelative(id));

    InstalledApp? ReadState(string id)
    {
        var path = Path.Combine(AppRoot(id), "installed.json");
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var state = JsonSerializer.Deserialize<InstalledApp>(stream, CatalogIO.Json) ?? throw new InvalidDataException(T("Poškozený stav instalace.", "The installation record is damaged."));
        CatalogIO.ParseVersion(state.Version);
        return state;
    }

    string Entry(string id, InstalledApp state) => CatalogIO.Inside(CatalogIO.Inside(AppRoot(id), state.Directory), state.EntryPoint);

    public InstalledApp? GetInstalled(string id)
    {
        var state = ReadState(id);
        if (state != null && !File.Exists(Entry(id, state)))
            throw new InvalidDataException(T($"Chybí nainstalovaný soubor: {id}. Nainstalujte stejnou nebo novější verzi.", $"The installed file for {id} is missing. Install the same version or a newer one."));
        return state;
    }

    public string? Executable(string id)
    {
        var state = GetInstalled(id);
        return state == null ? null : Entry(id, state);
    }

    public async Task InstallAsync(StoreApp app, string source, Action<string>? progress, CancellationToken ct = default,
        Action<long,long>? bytesReceived = null, Func<Task>? beforeInstall = null)
    {
        ct.ThrowIfCancellationRequested();
        CatalogIO.Validate(new Catalog { Apps = [app] });
        if (app.Kind is not ("portable-zip" or "portable-exe")) throw new InvalidOperationException(T("Tento balíček není přenosná aplikace pro Windows.", "This package is not a portable Windows app."));
        var appRoot = AppRoot(app.Id);
        Directory.CreateDirectory(appRoot);
        // Per-app process lock also protects callers outside the desktop UI.
        using var guard = new FileStream(Path.Combine(appRoot, ".install-lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var installed = ReadState(app.Id);
        if (installed != null)
        {
            var existing = Entry(app.Id, installed);
            int order = CatalogIO.ParseVersion(app.Version).CompareTo(CatalogIO.ParseVersion(installed.Version));
            if (order < 0 || (order == 0 && File.Exists(existing)))
                throw new InvalidOperationException(T("Stejná nebo novější verze je již nainstalovaná.", "This version or a newer version is already installed."));
        }
        var folder = "versions/" + app.Version + "-" + Guid.NewGuid().ToString("N");
        var staging = CatalogIO.Inside(appRoot, folder);
        var package = Path.Combine(appRoot, Guid.NewGuid().ToString("N") + ".download");
        bool committed = false;
        try
        {
            await CatalogIO.DownloadAsync(app, source, package, progress, ct, bytesReceived);
            if (beforeInstall != null) await beforeInstall();
            ct.ThrowIfCancellationRequested();
            using var locked = File.OpenRead(package);
            if (!Convert.ToHexString(await SHA256.HashDataAsync(locked, ct)).Equals(app.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("Balíček se po ověření změnil.", "The verified package has changed."));
            var entry = CatalogIO.Inside(staging, app.EntryPoint);
            if (app.Kind == "portable-zip")
            {
                progress?.Invoke(T("Rozbaluji a kontroluji balíček…", "Extracting and checking the package…"));
                if (ExpanderPackage.IsPayload(app, source))
                    await ExpanderPackage.InstallAsync(package, staging, ct);
                else
                {
                    locked.Position = 0;
                    await ExtractAsync(locked, staging, ct);
                }
            }
            else
            {
                Directory.CreateDirectory(staging);
                locked.Position = 0;
                await using var target = new FileStream(entry, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await locked.CopyToAsync(target, ct);
            }
            if (!File.Exists(entry) || new FileInfo(entry).Length == 0) throw new InvalidDataException(T("Balíček neobsahuje deklarované EXE nebo je soubor prázdný.", "The declared EXE is missing or empty."));
            progress?.Invoke(T("Aktivuji novou verzi…", "Activating the new version…"));
            ct.ThrowIfCancellationRequested();
            // The old version and its user files remain intact if download/extraction fails.
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
            {
                using var input = File.OpenRead(path);
                files[Path.GetRelativePath(staging, path).Replace('\\', '/')] = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
            }
            ct.ThrowIfCancellationRequested();
            CatalogIO.WriteAtomic(Path.Combine(appRoot, "installed.json"),
                new InstalledApp(app.Version, folder, app.EntryPoint) { PackageFiles = files });
            committed = true;
            progress?.Invoke(T("Instalace dokončena.", "Installation complete."));
        }
        finally
        {
            if (File.Exists(package)) File.Delete(package);
            if (!committed && Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    // Only remove unmodified files from the active release. Never recurse into
    // user-created folders or delete untracked files next to the executable.
    public async Task UninstallAsync(string id, string expected, CancellationToken ct)
    {
        var root = AppRoot(id);
        static void CheckPath(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(T("Složka obsahuje odkaz.", "The folder contains a link."));
        }
        CheckPath(Root);
        CheckPath(root);
        using var guard = new FileStream(Path.Combine(root, ".install-lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var state = ReadState(id);
        var prefix = "versions/" + expected + "-";
        if (state == null || state.Version != expected || !state.Directory.StartsWith(prefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(state.Directory[prefix.Length..], "N", out _))
            throw new IOException(T("Instalace se změnila.", "The installation has changed."));
        var release = CatalogIO.Inside(root, state.Directory);
        CheckPath(Path.Combine(root, "versions"));
        CheckPath(release);
        var remove = new List<string>();
        var folders = new HashSet<string> { release };
        foreach (var (relative, hash) in state.PackageFiles ?? new() { [state.EntryPoint] = "" })
        {
            var path = CatalogIO.Inside(release, relative);
            if (!File.Exists(path)) continue;
            for (var dir = Path.GetDirectoryName(path)!; dir != release; dir = Path.GetDirectoryName(dir)!)
            {
                CheckPath(dir);
                folders.Add(dir);
            }
            CheckPath(path);
            using var stream = File.OpenRead(path);
            if (hash == "" || Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)) == hash)
                remove.Add(path);
        }
        ct.ThrowIfCancellationRequested();
        // Attempt the entry point first so a running app keeps its other files.
        foreach (var path in remove.OrderByDescending(p => p == Entry(id, state))) File.Delete(path);
        File.Delete(Path.Combine(root, "installed.json"));
        foreach (var dir in folders.OrderByDescending(d => d.Length))
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    internal static async Task ExtractAsync(Stream archive, string root, CancellationToken ct)
    {
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen:true);
        if (zip.Entries.Count > 20000) throw new InvalidDataException(T("Příliš mnoho souborů v balíčku.", "The package contains too many files."));
        long expanded = 0;
        var buffer = new byte[81920];
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var name = item.FullName.TrimEnd('/');
            var target = CatalogIO.Inside(root, name);
            if (!names.Add(name) || ((item.ExternalAttributes >> 16) & 0xF000) == 0xA000 || (item.ExternalAttributes & 0x400) != 0)
                throw new InvalidDataException(T("Duplicitní cesta nebo odkaz v ZIP.", "The ZIP contains a duplicate path or a link."));
            expanded = checked(expanded + item.Length);
            if (expanded > 2L * 1024 * 1024 * 1024) throw new InvalidDataException(T("Rozbalený balíček přesahuje 2 GiB.", "The extracted package exceeds 2 GiB."));
            if (item.FullName.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using (var input = item.Open())
            await using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                long written = await CatalogIO.CopyLimited(input, output, item.Length, ct, buffer: buffer);
                if (written != item.Length) throw new InvalidDataException(T("Neúplný soubor v ZIP.", "A file in the ZIP is incomplete."));
            }
            File.SetLastWriteTime(target, item.LastWriteTime.LocalDateTime);
        }
    }
}
