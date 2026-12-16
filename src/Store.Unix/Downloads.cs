using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    internal sealed record DownloadRecord(string Version, string Path);
    Dictionary<string, DownloadRecord>? downloads;
    string IndexPath => Path.Combine(library.Root, "downloads.json");

    Dictionary<string, DownloadRecord> DownloadIndex
    {
        get
        {
            if (downloads != null) return downloads;
            try
            {
                if (File.Exists(IndexPath) && new FileInfo(IndexPath).Length <= 2_000_000)
                    downloads = JsonSerializer.Deserialize<Dictionary<string, DownloadRecord>>(File.ReadAllText(IndexPath), CatalogIO.Json);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
            return downloads ??= [];
        }
    }

    // Keep existing official keys and isolate files from catalogs with overlapping app IDs.
    string DownloadKey(Entry item) => library.Custom
        ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(library.LoadedSource)))
            + ":" + item.App.Id
        : item.App.Id;

    bool Downloaded(Entry e) => Downloadable(e) && DownloadIndex.TryGetValue(DownloadKey(e), out var saved)
        && saved != null && File.Exists(saved.Path);

    bool HasUpdate(Entry item)
    {
        if (!Downloaded(item)) return false;
        try { return CatalogIO.IsNewer(item.App.Version, DownloadIndex[DownloadKey(item)].Version); }
        catch (InvalidDataException) { return false; } // A malformed local version must not break browsing.
    }

    // Stage alongside the destination so a failed hash or interrupted transfer never replaces a good copy.
    static async Task SavePackage(StoreApp app, string source, string destination, bool replace, Action<string>? progress,
        CancellationToken ct, Func<bool>? stillCurrent = null)
    {
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, ".jirkastore-" + Guid.NewGuid().ToString("N") + ".part");
        await Task.Run(() => CatalogIO.DownloadAsync(app, source, temp, progress, ct), ct);
        try
        {
            ct.ThrowIfCancellationRequested();
            if (stillCurrent?.Invoke() == false) throw new OperationCanceledException();
            File.Move(temp, destination, replace);
        }
        finally { File.Delete(temp); }
    }

    async Task Download(Entry item)
    {
        if (transfer != null || !CheckCurrent(item) || Program.CheckDirectory != null) return;
        var app = item.App;
        var source = library.LoadedSource;
        var key = DownloadKey(item);
        bool update = HasUpdate(item);
        var ext = app.Kind switch { "apk" => ".apk", "portable-zip" => ".zip", _ => ".exe" };
        using var task = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        transfer = task;
        bool progressVisible = false;
        try
        {
            var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = update ? T("Uložit novou verzi do samostatného souboru", "Save the new version as a separate file") : T("Uložit ověřený soubor", "Save verified file"),
                SuggestedFileName = app.Id + "-" + app.Version + ext, DefaultExtension = ext[1..],
                ShowOverwritePrompt = true, FileTypeChoices = [new FilePickerFileType(item.Type) { Patterns = ["*" + ext] }]
            });
            if (target == null) return;
            using var storageFile = target;
            task.Token.ThrowIfCancellationRequested();
            if (!CheckCurrent(item)) return;
            var path = target.TryGetLocalPath() ?? throw new IOException(T("Zvolte místní složku pro uložení.", "Choose a local folder to save the file."));
            bool replace = File.Exists(path);
            if (replace && (update || DownloadIndex.Values.Any(d => d != null && string.Equals(d.Path, path,
                    OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))))
                throw new IOException(T("Zvolte nový název souboru. Původní balíček zůstane zachovaný.", "Choose a new file name to keep the original package."));
            var label = Text(T("Připravuji stažení…", "Preparing download…"), 14, Subtle);
            var progress = Stack(16, label, Activity(T("Stahování souboru", "File download")),
                ActionButton(T("Zrušit stažení", "Cancel download"), "close", task.Cancel));
            Panel(app.DisplayName, progress, 480, task.Cancel);
            progressVisible = true;
            string latest = label.Text!;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) => label.Text = Volatile.Read(ref latest);
            timer.Start();
            try
            {
                // Resume on the UI thread for the final source check and atomic rename.
                await SavePackage(app, source, path, replace && !update, status => Volatile.Write(ref latest, status),
                    task.Token, () => IsCurrent(item));
            }
            finally { timer.Stop(); }
            DownloadIndex[key] = new(app.Version, path);
            RenderPage();
            try { CatalogIO.WriteAtomic(IndexPath, DownloadIndex); }
            catch (Exception) { Notify(T("Soubor je uložený a ověřený. Zápis do knihovny se nezdařil.", "The file was verified and saved, but could not be added to your library.")); return; }
            Notify(T("Soubor ověřen a uložen. ", "File verified and saved. ") + Path.GetFileName(path));
        }
        catch (OperationCanceledException) { Notify(T("Stažení bylo zrušeno.", "Download canceled.")); }
        catch (Exception ex) { Notify(T("Stažení se nezdařilo. ", "Download failed. ") + ex.Message); }
        finally
        {
            transfer = null;
            if (progressVisible && !changingSource) ClosePanel();
        }
    }
}
