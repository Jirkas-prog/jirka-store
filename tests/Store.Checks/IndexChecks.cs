using System.Net;
using System.Text.Json;
using Jirka.Store;

internal static class IndexChecks
{
    const string Owner = "Jirkas-prog";
    const string Listing = "https://api.github.com/users/" + Owner + "/repos?type=owner&sort=full_name&per_page=100&page=";
    static string Raw(string name, string branch = "main") => $"https://raw.githubusercontent.com/{Owner}/{name}/{branch}/";
    static string Manifest(string name, string branch = "main") => Raw(name, branch) + "jirka-store.json";
    static object Repo(string name, string branch = "main", bool hidden = false, bool fork = false, bool archived = false, string login = Owner)
        => new { name, default_branch = branch, @private = hidden, fork, archived, owner = new { login } };
    static byte[] Json<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, CatalogIO.Json);
    static byte[] Rows(params StoreApp[] apps) => Json(new Catalog { Apps = [.. apps] });

    static StoreApp App(string repo, string version = "1.0.0") => new()
    {
        Id = repo, Name = repo, Description = "Index fixture", Category = "pc", Kind = "portable-exe",
        Version = version, EntryPoint = "test.exe", Sha256 = new string('b', 64),
        Repository = $"https://github.com/{Owner}/{repo}",
        Url = $"https://github.com/{Owner}/{repo}/releases/download/v{version}/test.exe",
        IconUrl = Raw(repo) + "icon.png", ScreenshotUrl = Raw(repo) + "preview.jpg"
    };

    // Every request, including the repository list, must match a local fixture.
    static GitHubIndex.Reader Reader(params (string Repo, Func<byte[]> Read)[] repos) =>
        (url, limit, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            if (url == Listing + "1")
                return Task.FromResult(Json(repos.Select(x => Repo(x.Repo))));
            var read = repos.Single(x => Manifest(x.Repo) == url).Read;
            var bytes = read();
            if (bytes.Length > limit) throw new InvalidDataException();
            return Task.FromResult(bytes);
        };

    public static async Task Run(string root, Action<bool, string> check)
    {
        async Task Throws<T>(Func<Task> run, string label) where T : Exception
        {
            try { await run(); }
            catch (T) { check(true, label); return; }
            throw new Exception("Expected " + typeof(T).Name + ": " + label);
        }

        var first = App("first");
        var second = App("second");
        var verified = GitHubIndex.ReadManifest("first", Rows(first)).Apps.Single();
        check(verified == first with { SourceRepo = "first" }, "manifest binds the app to its publishing repository");
        foreach (var (test, bad) in new (string, StoreApp[])[]
        {
            ("empty", []), ("duplicate ID", [first, first]), ("missing description", [first with { Description = "" }]),
            ("spoofed publisher", [first with { SourceRepo = "second" }]),
            ("foreign project", [first with { Repository = second.Repository }]),
            ("missing icon", [first with { IconUrl = "" }]), ("foreign screenshot", [first with { ScreenshotUrl = second.ScreenshotUrl }]),
            ("lookalike media host", [first with { IconUrl = first.IconUrl.Replace(".com/", ".com.example/") }]),
            ("media URL with query", [first with { IconUrl = first.IconUrl + "?a=1" }]),
            ("unverified release", [first with { Sha256 = "" }]), ("foreign release", [first with { Url = second.Url }]),
            ("release path traversal", [first with { Url = first.Repository + "/releases/download/../../../second/releases/download/v1/test.exe" }]),
            ("encoded separator", [first with { Url = first.Url.Replace("test.exe", "bin%2ftest.exe") }]),
            ("missing release tag", [first with { Url = first.Repository + "/releases/download/test.exe" }]),
            ("release fragment", [first with { Url = first.Url + "#other" }]),
            ("extra release segment", [first with { Url = first.Url.Replace("test.exe", "bin/test.exe") }]),
            ("insecure release", [first with { Url = first.Url.Replace("https:", "http:") }]),
            ("reserved external app", [first with { Id = "esphome-installer" }])
        })
            await Throws<InvalidDataException>(() => Task.FromResult(GitHubIndex.ReadManifest("first", Rows(bad))), "manifest rejects " + test);

        var initial = await GitHubIndex.RefreshAsync(new Catalog(), default, Reader(("second", () => Rows(second)), ("first", () => Rows(first))));
        check(initial.Apps.Select(a => a.Id).SequenceEqual(["first", "second"]), "empty index discovers and sorts published apps");
        var update = App("first", "1.10.0") with { IconUrl = Raw("first") + "v2.png" };
        var newer = await GitHubIndex.RefreshAsync(initial, default, Reader(("first", () => Rows(update)), ("second", () => Rows(second))));
        check(newer.Apps[0] == update with { SourceRepo = "first" } && initial.Apps[0] == verified, "refresh updates a row without mutating its baseline");
        foreach (var (id, former, current) in new[]
        {
            ("cooltakt", "workflow-teploty", "workflow-thermal-control"),
            ("esp-termostat", "esp-termostat", "esp-thermostat"),
            ("esp-termostat-solo", "esp-termostat-solo", "esp-thermostat-solo"),
            ("rozcestnik-android", "rozcestnik-android", "app-launcher-android")
        })
        {
            var oldRow = App(former) with { Id = id, SourceRepo = former };
            var saved = new Catalog { Apps = [oldRow] };
            var renamed = App(current) with { Id = id };
            var after = await GitHubIndex.RefreshAsync(saved, default, Reader((current, () => Rows(renamed))));
            check(after.Apps.Single() == renamed with { SourceRepo = current }, id + " migrates on the first refresh");
            var offline = GitHubIndex.Merge(saved, [(current, null)]);
            check(offline.Apps.Single() == oldRow, id + " keeps its cache when the new source times out");
            var rollback = GitHubIndex.Merge(after, [(former, saved)]);
            check(rollback.Apps.Count == 0, id + " cannot be reclaimed at the old address");
            var unrelated = new Catalog { Apps = [oldRow with { Id = "unrelated" }] };
            var aliasConflict = GitHubIndex.Merge(unrelated, [(current, new Catalog { Apps = [renamed with { Id = "unrelated" }] })]);
            check(aliasConflict.Apps.Count == 0, id + " migration is restricted to that ID");
        }
        var unchanged = await GitHubIndex.RefreshAsync(newer, default, Reader(("first", () => Rows(first)), ("second", () => Rows(second))));
        check(unchanged.Apps.SequenceEqual(newer.Apps), "older releases cannot downgrade a cached row");

        var apk = first with { Category = "android", Kind = "apk", PackageName = "org.example.test", VersionCode = 20,
            EntryPoint = "", Url = first.Url.Replace("test.exe", "test.apk") };
        var mobile = GitHubIndex.ReadManifest("first", Rows(apk));
        var lowerCode = apk with { Version = "2.0.0", VersionCode = 19 };
        var safeMobile = await GitHubIndex.RefreshAsync(mobile, default, Reader(("first", () => Rows(lowerCode))));
        check(safeMobile.Apps.Single() == mobile.Apps.Single(), "higher display version cannot downgrade Android versionCode");

        const string craftRepo = "artcraft_android";
        var craft = App(craftRepo) with
        {
            Id = "cadcraft", Category = "android", Kind = "apk", PackageName = "com.artcraft.cadcraft",
            EntryPoint = "", VersionCode = 16779521, Url = Raw(craftRepo) + "apk/cadcraft-16779521.apk"
        };
        var hub = craft with
        {
            Id = "craft-hub", PackageName = "cz.jirkas.crafthub", VersionCode = 10002,
            Url = Raw(craftRepo) + "apk/craft-hub-10002.apk"
        };
        var suite = await GitHubIndex.RefreshAsync(new Catalog(), default, Reader((craftRepo, () => Rows(craft, hub))));
        check(suite.Apps.All(a => a.SourceRepo == craftRepo) && suite.Apps.Select(a => a.Id).ToHashSet().SetEquals([craft.Id, hub.Id]),
            "Craft collection publishes separate APKs from its own versioned folder");
        foreach (var (label, bad) in new (string, StoreApp)[]
        {
            ("different versionCode", craft with { VersionCode = 1 }),
            ("wrong project", craft with { Url = craft.Url.Replace(craftRepo, "other") }),
            ("wrong branch", craft with { Url = craft.Url.Replace("/main/", "/test/") }),
            ("wrong directory", craft with { Url = craft.Url.Replace("/apk/", "/untrusted/") }),
            ("missing checksum", craft with { Sha256 = "" }),
            ("unexpected query", craft with { Url = craft.Url + "?raw=1" }),
            ("unversioned raw APK", craft with { Url = Raw(craftRepo) + "apk/cadcraft.apk" }),
            ("non-APK", craft with { Kind = "link", InstallUrl = craft.Repository })
        })
            await Throws<InvalidDataException>(() => Task.FromResult(GitHubIndex.ReadManifest(craftRepo, Rows(bad))), "Craft rejects " + label);
        var other = apk with { Url = Raw("first") + "apk/test-20.apk" };
        await Throws<InvalidDataException>(() => Task.FromResult(GitHubIndex.ReadManifest("first", Rows(other))),
            "Craft raw hosting exception does not apply to other projects");

        foreach (var (label, fail) in new (string, Func<byte[]>)[]
        {
            ("server outage", () => throw new HttpRequestException("offline", null, HttpStatusCode.ServiceUnavailable)),
            ("timeout", () => throw new TaskCanceledException()),
            ("broken JSON", () => "{"u8.ToArray()),
            ("wrong project", () => Rows(first))
        })
        {
            var partial = await GitHubIndex.RefreshAsync(initial, default, Reader(("first", () => Rows(update)), ("second", fail)));
            check(partial.Apps.SequenceEqual(newer.Apps), label + " preserves the failed project and updates healthy projects");
        }
        static byte[] Missing() => throw new HttpRequestException("missing", null, HttpStatusCode.NotFound);
        var removed = await GitHubIndex.RefreshAsync(initial, default, Reader(("first", () => Rows(first)), ("second", Missing)));
        check(removed.Apps.SequenceEqual([verified]), "404 removes only an intentionally retired manifest");
        await Throws<InvalidDataException>(() => GitHubIndex.RefreshAsync(initial, default, Reader(("first", Missing), ("second", Missing))),
            "all 404s cannot erase the last valid catalog");
        await Throws<HttpRequestException>(() => GitHubIndex.RefreshAsync(initial, default, (_, _, _) => throw new HttpRequestException("offline")),
            "repository list outage is reported for caller fallback");
        await Throws<InvalidDataException>(() => GitHubIndex.RefreshAsync(initial, default, Reader()), "empty repository list cannot replace the catalog");

        var impostor = App("attacker", "99.0.0") with { Id = "first" };
        var conflict = await GitHubIndex.RefreshAsync(initial, default, Reader(("attacker", () => Rows(impostor)), ("first", () => Rows(first))));
        check(conflict.Apps.SequenceEqual([verified]), "existing IDs stay reserved even if another publisher sorts first");
        var outage = await GitHubIndex.RefreshAsync(initial, default, Reader(("attacker", () => Rows(impostor)), ("first", () => throw new IOException())));
        check(outage.Apps.SequenceEqual([verified]), "a publisher outage cannot transfer its ID");

        using var cancel = new CancellationTokenSource();
        await Throws<OperationCanceledException>(() => GitHubIndex.RefreshAsync(initial, cancel.Token,
            Reader(("first", () => { cancel.Cancel(); return Rows(first); }))), "cancellation during manifest read prevents a partial result");
        await Throws<OperationCanceledException>(() => GitHubIndex.RefreshAsync(initial, cancel.Token,
            (_, _, _) => throw new Exception("unexpected I/O")), "pre-cancellation makes no requests");

        var page1 = Enumerable.Range(0, 100).Select(i => Repo("hidden-" + i, hidden: true)).ToArray();
        int fetched = 0;
        var paged = await GitHubIndex.RefreshAsync(new Catalog(), default, (url, limit, token) =>
        {
            Interlocked.Increment(ref fetched);
            if (url == Listing + "1") return Task.FromResult(Json(page1));
            if (url == Listing + "2") return Task.FromResult(Json(new[] { Repo("first", "feature/test build"), Repo("fork", fork: true),
                Repo("archive", archived: true), Repo("other", login: "other"), Repo(Owner), Repo("bad/name") }));
            if (url == Manifest("first", "feature/test%20build")) return Task.FromResult(Rows(first));
            throw new Exception("Unexpected page, branch or excluded repository: " + url);
        });
        check(fetched == 3 && paged.Apps.SequenceEqual([verified]), "pagination filters repositories and URL-escapes branch segments");
        int pages = 0;
        await Throws<InvalidDataException>(() => GitHubIndex.RefreshAsync(initial, default, (_, _, _) =>
            { pages++; return Task.FromResult(Json(page1)); }), "endless repository pagination fails closed");
        check(pages == 20, "repository list is capped at twenty pages");

        var changed = first with { ScreenshotUrl = Raw("first") + "new.jpg" };
        var newArt = (await GitHubIndex.RefreshAsync(initial, default, Reader(("first", () => Rows(changed))))).Apps.Single();
        string? Picture(StoreApp item, bool icon) => GitHubIndex.MediaPath(item, root, icon);
        check(Picture(verified, true) == Picture(newArt, true) && Picture(verified, false) != Picture(newArt, false)
            && Picture(verified, false) != Picture(newer.Apps[0], false), "media cache keys track same-version URL changes and release versions");
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        await GitHubIndex.CacheMediaAsync(removed, root, default, (url, _, _) =>
            Task.FromResult(url == first.IconUrl ? png : "<html>error</html>"u8.ToArray()));
        check(File.ReadAllBytes(Picture(verified, true)!).SequenceEqual(png) && !File.Exists(Picture(verified, false)),
            "valid PNG cached, non-image response ignored");
        await GitHubIndex.CacheMediaAsync(removed, root, default, (url, _, _) =>
            url == first.IconUrl ? throw new Exception("cached icon fetched again") : throw new HttpRequestException());
        check(!Directory.EnumerateFiles(Path.Combine(root, "media"), "*.part").Any(), "cache hits skip downloads and interrupted media leave no partial files");
    }
}
