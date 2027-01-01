using System.IO.Compression;
using System.Security.Cryptography;
using Jirka.Store;

var root = Path.Combine(Path.GetTempPath(), "JirkaStore-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; Console.WriteLine("PASS " + message); }
async Task Reject(Func<Task> action, string message)
{
    bool rejected = false;
    try { await action(); } catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or OperationCanceledException) { rejected = true; }
    Check(rejected, message);
}
async Task Expect<T>(Func<Task> action, string message) where T : Exception
{
    try { await action(); }
    catch (T) { Check(true, message); return; }
    throw new Exception(message);
}
StoreApp Portable(string version, string content = "MZ portable fixture")
{
    var file = Guid.NewGuid().ToString("N") + ".exe";
    var path = Path.Combine(root, file);
    File.WriteAllText(path, content);
    return new StoreApp { Id = "single", Name = "Single", Category = "pc", Kind = "portable-exe", Version = version, Url = file, EntryPoint = "Single.exe", Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) };
}
StoreApp Package(string version, string file = "app.exe", string content = "executable fixture")
{
    var name = Guid.NewGuid().ToString("N") + ".zip";
    using (var zip = ZipFile.Open(Path.Combine(root, name), ZipArchiveMode.Create))
    using (var writer = new StreamWriter(zip.CreateEntry(file).Open())) writer.Write(content);
    return new StoreApp { Id = "sample", Name = "Test", Category = "pc", Kind = "portable-zip", Version = version, Url = name, EntryPoint = "app.exe", Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, name)))) };
}
try
{
    await IndexChecks.Run(root, Check);
    await ReleaseChecks.Run(root, Check);
    var localized = new StoreApp { Id = "sample", Category = "other", Name = "Ukázka", NameEn = "Sample",
        Description = "Český text", DescriptionEn = "English copy" };
    var originalJson = System.Text.Json.JsonSerializer.Serialize(localized, CatalogIO.Json);
    StoreText.Language = "en";
    Check(localized.DisplayName == "Sample" && localized.DisplayDescription == "English copy", "English app metadata");
    Check(!originalJson.Contains("displayName") && !originalJson.Contains("displayDescription") &&
        originalJson == System.Text.Json.JsonSerializer.Serialize(localized, CatalogIO.Json), "language never changes serialized manifest");
    var custom = localized with { NameEn = null, DescriptionEn = " ", Description = "Custom notes" };
    Check(custom.DisplayName == custom.Name && custom.DisplayDescription == custom.Description, "custom catalog fallback preserves original copy");
    Check(CatalogIO.CategoryName("other") == "Other", "English category");
    try { CatalogIO.ParseVersion("bad"); Check(false, "expected validation error"); }
    catch (InvalidDataException ex) { Check(ex.Message.StartsWith("Use a version"), "localized shared error"); }
    StoreText.Language = "cs";
    Check(localized.DisplayName == localized.Name && localized.DisplayDescription == localized.Description, "switch back to Czech");
    await Reject(() => Task.Run(() => CatalogIO.Validate(new Catalog { Apps = [localized with {NameEn = new string('a',121)}] })),
        "reject oversized translated names");
    var source = Path.Combine(root, "catalog.json");
    var installer = new PortableInstaller(Path.Combine(root, "apps"));
    var first = Package("1.0.0");
    CatalogIO.WriteAtomic(source, new Catalog { Apps = [first] });
    var parsed = await CatalogIO.LoadAsync(source);
    Check(parsed.Apps.Single().Id == "sample", "catalog roundtrip");
    foreach (var (category, label) in new[] { ("linux", "Linux"), ("macos", "macOS") })
    {
        var desktop = new StoreApp { Id = "store-" + category, Name = "Store", Category = category,
            Kind = "link", InstallUrl = "https://example.org/releases" };
        CatalogIO.Validate(new Catalog { Apps = [desktop] });
        Check(CatalogIO.CategoryName(category) == label, label + " catalog category");
        await Reject(() => installer.InstallAsync(first with { Category = category }, source, null),
            "Windows ZIP cannot be relabeled as " + label);
        await Reject(() => installer.InstallAsync(Portable("1.0.0") with { Category = category }, source, null),
            "Windows EXE cannot be relabeled as " + label);
    }
    await installer.InstallAsync(first, source, null);
    var firstExe = installer.Executable("sample")!;
    Check(File.ReadAllText(firstExe) == "executable fixture", "fresh install points to verified package");
    var second = Package("1.1.0", content: "new version");
    await installer.InstallAsync(second, source, null);
    Check(installer.GetInstalled("sample")!.Version == "1.1.0" && File.ReadAllText(installer.Executable("sample")!) == "new version", "update activates new version");
    Check(File.Exists(firstExe), "update retains previous version and its files");
    await Reject(() => installer.InstallAsync(first, source, null), "downgrade refused");
    await Reject(() => installer.InstallAsync(second, source, null), "same version refused");
    var corrupt = Package("1.2.0") with { Sha256 = new string('0', 64) };
    await Reject(() => installer.InstallAsync(corrupt, source, null), "checksum mismatch refused");
    Check(installer.GetInstalled("sample")!.Version == "1.1.0", "failed update preserves active version");
    var traversal = Package("1.2.0", "../../escape.exe");
    await Reject(() => installer.InstallAsync(traversal, source, null), "ZIP traversal refused");
    Check(!File.Exists(Path.Combine(root, "escape.exe")), "ZIP cannot escape installation root");
    await Reject(() => installer.InstallAsync(Package("1.2.0", "wrong.exe"), source, null), "missing declared executable refused");
    var cts = new CancellationTokenSource(); cts.Cancel();
    await Reject(() => installer.InstallAsync(Package("1.2.0"), source, null, cts.Token), "cancellation leaves previous install intact");
    Check(installer.GetInstalled("sample")!.Version == "1.1.0", "active version intact after cancellation");
    foreach (var bad in new[] { "../escape", "C:/Windows/test", "x:stream", "AUX.txt", "folder\\file", "a/../b", "a/b.", "/root" })
        await Reject(() => { CatalogIO.SafeRelative(bad); return Task.CompletedTask; }, "unsafe path rejected: " + bad);
    await Reject(() => { CatalogIO.Validate(new Catalog { Apps = [first, first] }); return Task.CompletedTask; }, "duplicate IDs refused");
    await Reject(() => { CatalogIO.Validate(new Catalog { Apps = [first with { Url = "http://example.org/app.zip" }] }); return Task.CompletedTask; }, "HTTP package refused");
    await Reject(() => { CatalogIO.Validate(new Catalog { Apps = [first with { Kind = "script" }] }); return Task.CompletedTask; }, "arbitrary script install kind refused");
    Check(CatalogIO.IsNewer("1.10.0", "1.9.0") && !CatalogIO.IsNewer("1.0.0", "1.0.0.0"), "numeric version comparison");
    var occupied = Path.Combine(root, "occupied.zip"); File.WriteAllText(occupied, "keep me");
    try { await CatalogIO.DownloadAsync(first, source, occupied, null, default); } catch (IOException) { }
    Check(File.ReadAllText(occupied) == "keep me", "download never removes an existing destination");

    // These HTTP fixtures are in-memory delegates. No network request is made.
    const string remoteSource = "https://example.invalid/catalog/catalog.json";
    static Task<HttpResponseMessage> ServerTimeout(Uri uri, CancellationToken token) =>
        Task.FromException<HttpResponseMessage>(new TaskCanceledException("Synthetic network timeout"));
    await Expect<HttpRequestException>(() => CatalogIO.LoadAsync(remoteSource, default, ServerTimeout), "catalog timeout allows offline fallback");
    await Expect<HttpRequestException>(() => CatalogIO.DownloadAsync(first, remoteSource, occupied, null, default, ServerTimeout), "package timeout is a network error");
    using (var user = new CancellationTokenSource())
    {
        await Expect<OperationCanceledException>(() => CatalogIO.LoadAsync(remoteSource, user.Token, (_, token) =>
        {
            user.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(token);
        }), "user cancellation is distinct from network timeout");
    }

    var exe1 = Portable("1.0.0");
    var exe2 = Portable("1.1.0", "MZ updated");
    var link = exe1 with { Kind = "link", InstallUrl = "https://example.invalid/app", Url = "https://example.invalid/app.exe" };
    CatalogIO.Validate(new Catalog { Apps = [link] });
    var converted = link with { Kind = "portable-exe" };
    CatalogIO.Validate(new Catalog { Apps = [converted] });
    await Reject(() => installer.InstallAsync(link, source, null), "link remains external until explicitly converted");
    var downloaded = Path.Combine(root, "downloaded.exe");
    long receivedBytes=0, expectedBytes=0;
    await CatalogIO.DownloadAsync(converted, remoteSource, downloaded, null, default, (uri, token) =>
    {
        Check(uri == new Uri(converted.Url), "HTTPS EXE uses the declared package URL");
        return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(File.ReadAllBytes(Path.Combine(root, exe1.Url))) });
    }, (received,total)=>(receivedBytes,expectedBytes)=(received,total));
    Check(File.ReadAllText(downloaded) == "MZ portable fixture", "simulated HTTPS EXE download verified");
    Check(receivedBytes>0 && receivedBytes==expectedBytes && receivedBytes==new FileInfo(downloaded).Length,"progress uses the real transfer length");
    var unknownLength=Path.Combine(root,"streamed.exe");
    await CatalogIO.DownloadAsync(converted,remoteSource,unknownLength,null,default,(uri,token)=>
    {
        var content=new ByteArrayContent(File.ReadAllBytes(Path.Combine(root,exe1.Url)));
        content.Headers.ContentLength=null;
        return Task.FromResult(new HttpResponseMessage {Content=content});
    }, (received,total)=>(receivedBytes,expectedBytes)=(received,total));
    Check(expectedBytes==0 && receivedBytes==new FileInfo(unknownLength).Length,"unknown length reports no invented total");
    foreach (var invalid in new[] { exe1 with { EntryPoint = "nested/tool.exe" }, exe1 with { EntryPoint = "tool.txt" }, exe1 with { Url = "http://example.invalid/test.exe" }, exe1 with { Sha256 = "" } })
        await Expect<InvalidDataException>(() => installer.InstallAsync(invalid, source, null), "invalid portable EXE refused");

    var fileUri = new Uri(source).AbsoluteUri;
    Check((await CatalogIO.LoadAsync(fileUri)).Apps.Single().Id == first.Id, "local catalog file URI loads offline");
    await Expect<OperationCanceledException>(() => installer.InstallAsync(exe1, source, null, cts.Token), "pre-cancelled EXE install is cancelled before staging");
    var singleDir = Path.Combine(installer.Root, exe1.Id);
    Check(!Directory.Exists(singleDir), "pre-cancellation creates no app directory or lock");
    await installer.InstallAsync(exe1, fileUri, null);
    var original = installer.Executable(exe1.Id)!;
    Check(Path.GetFileName(original) == exe1.EntryPoint && File.ReadAllText(original) == "MZ portable fixture", "offline EXE uses declared file name");
    var statePath = Path.Combine(singleDir, "installed.json");
    var state = File.ReadAllBytes(statePath);
    await Expect<InvalidDataException>(() => installer.InstallAsync(exe2 with { Sha256 = new string('0', 64) }, source, null), "EXE checksum mismatch rejected");
    await Expect<InvalidDataException>(() => installer.InstallAsync(Portable("1.1.0", ""), source, null), "empty EXE refused");
    foreach (var phase in new[] { "Stahuji", "Ověřuji", "Aktivuji" })
    {
        using var cancel = new CancellationTokenSource();
        await Expect<OperationCanceledException>(() => installer.InstallAsync(exe2, source, message =>
        {
            if (message.StartsWith(phase, StringComparison.Ordinal)) cancel.Cancel();
        }, cancel.Token), "EXE cancellation during " + phase);
        Check(File.ReadAllBytes(statePath).SequenceEqual(state) && installer.Executable(exe1.Id) == original,
            "cancellation leaves the active pointer untouched");
    }
    Check(!Directory.EnumerateFiles(singleDir, "*.download").Any() && Directory.GetDirectories(Path.Combine(singleDir, "versions")).Length == 1, "failed EXE updates clean staging files");
    await installer.InstallAsync(exe2, source, null);
    Check(File.ReadAllText(installer.Executable(exe2.Id)!) == "MZ updated" && File.Exists(original), "EXE update preserves the old version");
    await Expect<InvalidOperationException>(() => installer.InstallAsync(exe2, source, null), "healthy EXE cannot be reinstalled accidentally");
    File.Delete(installer.Executable(exe2.Id)!);
    await Expect<InvalidOperationException>(() => installer.InstallAsync(exe1, source, null), "broken installation still refuses a downgrade");
    await installer.InstallAsync(exe2, source, null);
    Check(File.ReadAllText(installer.Executable(exe2.Id)!) == "MZ updated" && File.Exists(original), "same version can repair a missing EXE");
    var active = installer.Executable(exe2.Id)!;
    var personal = Path.Combine(Path.GetDirectoryName(active)!, "preferences.json");
    File.WriteAllText(personal, "keep");
    await Expect<IOException>(() => installer.UninstallAsync(exe2.Id, exe1.Version, default), "stale uninstall refused");
    Check(File.Exists(active), "uninstall mismatch keeps the current program");
    await installer.UninstallAsync(exe2.Id, exe2.Version, default);
    Check(installer.GetInstalled(exe2.Id) == null && !File.Exists(active), "active portable release removed");
    Check(File.ReadAllText(personal) == "keep" && File.Exists(original), "uninstall preserves user files and earlier releases");
    using (var cancel = new CancellationTokenSource())
    using (var input = new MemoryStream(new byte[512 * 1024]))
    using (var output = new MemoryStream())
    {
        await Expect<OperationCanceledException>(() => CatalogIO.CopyLimited(input, output, input.Length, cancel.Token, _ => cancel.Cancel()), "copy can be cancelled inside a single ZIP entry");
        Check(output.Length > 0 && output.Length < input.Length, "single entry copy stops before the next block");
    }
    using (var cancel = new CancellationTokenSource())
    {
        await Expect<OperationCanceledException>(() => installer.InstallAsync(Package("1.2.0"), source, message =>
        {
            if (message.StartsWith("Aktivuji", StringComparison.Ordinal)) cancel.Cancel();
        }, cancel.Token), "ZIP cancellation between extraction and activation");
        Check(installer.GetInstalled(first.Id)!.Version == "1.1.0", "cancelled staged ZIP preserves the old version");
    }
    foreach (var path in args.Where(a => !a.StartsWith("--")))
    {
        var catalog = await CatalogIO.LoadAsync(path);
        Check(catalog.Apps.Count > 0, "real catalog valid: " + path);
        if (Path.GetFileName(path) == "desktop.json")
        {
            var allListings = catalog.Apps.ToArray();
            var clients = new[] { "pc", "android", "linux", "macos" };
            var listed = new HashSet<string>();
            foreach (var target in clients)
            {
                var native = catalog.ForClient(target);
                string clientId = ClientCatalog.StoreId(target);
                Check(native.Apps.Count > 0 && native.Apps.All(a => a.Category == target && listed.Add(a.Id)),
                    target + " contains no foreign or overlapping listings");
                Check(native.Apps.Single(a => a.Id.StartsWith("jirka-store-")).Id == clientId, target + " self-update identity");
                Check(native.Apps.SequenceEqual(allListings.Where(a => a.Category == target)), target + " retains catalog order and metadata");
                var publisher = native.Apps.Single(a => a.Id == clientId).SourceRepo;
                var mixed = GitHubIndex.Merge(native, [(publisher, null), ("sample", new Catalog
                {
                    Apps = clients.Select(key => new StoreApp { Id = "demo-" + key, Category = key, Name = "Example" }).ToList()
                })]).ForClient(target);
                Check(mixed.Apps.Single(a => a.Id.StartsWith("demo-")).Id == "demo-" + target,
                    target + " live merge stays isolated");
                Check(ReferenceEquals(mixed.Apps.Single(a => a.Id == clientId), native.Apps.Single(a => a.Id == clientId)),
                    target + " retained self-update data is not fresh");
                var foreign = new Catalog { Apps = allListings.Where(a => a.Category != target).ToList() };
                Check(foreign.ForClient(target).Apps.Count == 0, target + " incompatible catalog stays empty");
                var wrong = new StoreApp { Id = ClientCatalog.StoreId(clients.First(c => c != target)), Name = "Other build", Category = target };
                Check((new Catalog { Apps = [wrong] }).ForClient(target).Apps.Count == 0, target + " rejects mislabeled Store builds");
            }
            Check(catalog.Apps.SequenceEqual(allListings), "Master catalog is unchanged after per-client selection");
            Check(!listed.Overlaps(allListings.Where(a => !clients.Contains(a.Category)).Select(a => a.Id)), "Device-specific extensions stay out of app clients");
            StoreText.Language = "en";
            foreach (var app in catalog.Apps)
                Check(!string.IsNullOrWhiteSpace(app.DisplayDescription) && app.DisplayDescription != app.Description,
                    "English description for " + app.Id);
            StoreText.Language = "cs";
            foreach (var group in catalog.Apps.GroupBy(a => a.SourceRepo))
            {
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new Catalog { Apps = group.ToList() }, CatalogIO.Json);
                var verified = GitHubIndex.ReadManifest(group.Key, bytes);
                Check(verified.Apps.SequenceEqual(group), "real repository metadata: " + group.Key);
            }
        }
        if (args.Contains("--local"))
        {
            var app = catalog.Apps.First(a => a.Id == "wifi-scope");
            await installer.InstallAsync(app, path, null);
            Check(File.Exists(installer.Executable(app.Id)), "real WiFi Scope package installs from local catalog");
        }
        if (args.Contains("--online"))
        {
            var app = catalog.Apps.First(a => a.Id == "zephyr-termux");
            var destination = Path.Combine(root, "real.apk");
            await CatalogIO.DownloadAsync(app, path, destination, null, default);
            Check(new FileInfo(destination).Length == 37330, "real GitHub APK download and SHA-256");
        }
    }
    Console.WriteLine($"{checks} checks passed.");
}
finally
{
    var full = Path.GetFullPath(root);
    if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(full).StartsWith("JirkaStore-check-")) throw new Exception("Unsafe cleanup target");
    Directory.Delete(full, true);
}
