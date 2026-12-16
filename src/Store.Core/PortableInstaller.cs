using System.IO.Compression;
using System.Text.Json;

namespace Jirka.Store;

public sealed record InstalledApp(string Version, string Directory, string EntryPoint);

public sealed class PortableInstaller(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    string AppRoot(string id) => CatalogIO.Inside(Root, CatalogIO.SafeRelative(id));

    InstalledApp? ReadState(string id)
    {
        var path = Path.Combine(AppRoot(id), "installed.json");
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var state = JsonSerializer.Deserialize<InstalledApp>(stream, CatalogIO.Json) ?? throw new InvalidDataException("Poškozený stav instalace.");
        CatalogIO.ParseVersion(state.Version);
        return state;
    }

    string Entry(string id, InstalledApp state) => CatalogIO.Inside(CatalogIO.Inside(AppRoot(id), state.Directory), state.EntryPoint);

    public InstalledApp? GetInstalled(string id)
    {
        var state = ReadState(id);
        if (state != null && !File.Exists(Entry(id, state)))
            throw new InvalidDataException($"Chybí nainstalovaný soubor: {id}. Nainstalujte stejnou nebo novější verzi.");
        return state;
    }

    public string? Executable(string id)
    {
        var state = GetInstalled(id);
        return state == null ? null : Entry(id, state);
    }

    public async Task InstallAsync(StoreApp app, string source, Action<string>? progress, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        CatalogIO.Validate(new Catalog { Apps = [app] });
        if (app.Kind is not ("portable-zip" or "portable-exe")) throw new InvalidOperationException("Tento balíček není přenosná aplikace pro Windows.");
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
                throw new InvalidOperationException("Stejná nebo novější verze je již nainstalovaná.");
        }
        var folder = "versions/" + app.Version + "-" + Guid.NewGuid().ToString("N");
        var staging = CatalogIO.Inside(appRoot, folder);
        var package = Path.Combine(appRoot, Guid.NewGuid().ToString("N") + ".download");
        bool committed = false;
        try
        {
            await CatalogIO.DownloadAsync(app, source, package, progress, ct);
            ct.ThrowIfCancellationRequested();
            var entry = CatalogIO.Inside(staging, app.EntryPoint);
            if (app.Kind == "portable-zip")
            {
                progress?.Invoke("Rozbaluji a kontroluji balíček…");
                await Task.Run(() => ExtractAsync(package, staging, ct), ct);
            }
            else
            {
                Directory.CreateDirectory(staging);
                File.Move(package, entry);
            }
            if (!File.Exists(entry) || new FileInfo(entry).Length == 0) throw new InvalidDataException("Balíček neobsahuje deklarované EXE nebo je soubor prázdný.");
            progress?.Invoke("Aktivuji novou verzi…");
            ct.ThrowIfCancellationRequested();
            // The old version and its user files remain intact if download/extraction fails.
            CatalogIO.WriteAtomic(Path.Combine(appRoot, "installed.json"), new InstalledApp(app.Version, folder, app.EntryPoint));
            committed = true;
            progress?.Invoke("Instalace dokončena.");
        }
        finally
        {
            if (File.Exists(package)) File.Delete(package);
            if (!committed && Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    static async Task ExtractAsync(string archive, string root, CancellationToken ct)
    {
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count > 20000) throw new InvalidDataException("Příliš mnoho souborů v balíčku.");
        long expanded = 0;
        var buffer = new byte[81920];
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var name = item.FullName.TrimEnd('/');
            var target = CatalogIO.Inside(root, name);
            if (!names.Add(name) || ((item.ExternalAttributes >> 16) & 0xF000) == 0xA000 || (item.ExternalAttributes & 0x400) != 0)
                throw new InvalidDataException("Duplicitní cesta nebo odkaz v ZIP.");
            expanded = checked(expanded + item.Length);
            if (expanded > 2L * 1024 * 1024 * 1024) throw new InvalidDataException("Rozbalený balíček přesahuje 2 GiB.");
            if (item.FullName.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using (var input = item.Open())
            await using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                long written = await CatalogIO.CopyLimited(input, output, item.Length, ct, buffer: buffer);
                if (written != item.Length) throw new InvalidDataException("Neúplný soubor v ZIP.");
            }
            File.SetLastWriteTime(target, item.LastWriteTime.LocalDateTime);
        }
    }
}
