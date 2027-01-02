using Jirka.Store;
using Jirka.Store.Desktop;

static void Require(bool ok, string step)
{
    if (!ok) throw new InvalidOperationException(step);
}

if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
var qa = Directory.CreateTempSubdirectory("StoreChecks-");
try
{
    var model = new Library(qa.FullName, true);
    model.StartOffline();
    var products = model.Entries.Where(e => e.WindowsApp).ToList();
    Require(products.Count == 7 && products.Any(e => e.App.Id == "diskrest"), "Expected seven managed Windows packages");
    var deskimo = products.Single(e => e.App.Id == "deskimo");
    var deviceApp = WindowsPackage.Require(deskimo, "embedded");
    Require(deviceApp.Stop == "--stop" && deviceApp.Tray == "--tray" &&
        Path.GetFileName(deviceApp.Executable) == "Deskimo.exe", "Deskimo tray commands and install path");
    var expander = model.Entries.Single(e => e.App.Id == "immich-windows");
    ShortcutChecks.Run(qa.FullName);
    Require(expander.Portable && !expander.Setup && expander.App.EntryPoint == "VideoTunnel.exe", "Direct Immich installation");
    var candidate = expander.App with { Kind = "link", EntryPoint = Path.GetFileName(expander.App.Url) };
    Require(ExpanderPackage.ForHub(candidate, "https://example.org/catalog.json") == candidate, "Custom catalog trust");
    Require(ExpanderPackage.ForHub(candidate with { Url = candidate.Url+"?" }, "embedded").Kind == "link", "Unexpected package URL");
    Require((expander with { Installed = candidate.Version }).CanUninstall, "Remove installed portable");
    if (args is ["--inspect", _, var selected, ..])
        Require(args.Length == 3 && products.Any(e => e.App.Id == selected), "Unknown inspection target");
    foreach (var e in products)
    {
        var a = e.App;
        const string src = CatalogIO.DesktopSource;
        Require(e.Installed == "" && !e.Setup && !e.Portable && !e.CanUninstall, "Clean state");
        var package = WindowsPackage.Require(e, src);
        var older = e with { Installed = "0.0.1" };
        Require(WindowsPackage.MatchesUpdate(older, a.Version, src), "Expected managed upgrade");
        Require(!WindowsPackage.MatchesUpdate(e, a.Version, src), "No implicit first install");
        Require(!WindowsPackage.MatchesUpdate(older with { Broken = true }, a.Version, src), "No implicit repair");
        Require(!WindowsPackage.MatchesUpdate(older, "99.0.0", src), "Exact release required");
        Require(!WindowsPackage.MatchesUpdate(older, a.Version, "embedded"), "No offline upgrade");
        Require(!WindowsPackage.MatchesUpdate(older with { Installed = a.Version }, a.Version, src), "No reinstall");
        Require(!WindowsPackage.MatchesUpdate(older with { Installed = "99.0.0" }, a.Version, src), "No downgrade");
        Require(WindowsPackage.Match(a, "https://example.org/catalog.json") == null, "Custom source accepted");
        Require(WindowsPackage.Match(a with { SourceRepo = "other" }, src) == null, "Wrong repository");
        Require(WindowsPackage.Match(a with { Url = a.Url + "?download" }, src) == null, "Wrong package");
        Require(WindowsPackage.Match(a with { Sha256 = "" }, src) == null, "Missing digest");
        Require(WindowsPackage.Match(a with { EntryPoint = "other.exe" }, src) == null, "Wrong entry point");
        Require(WindowsPackage.Match(a with { Version = "1.2.3/../../other" }, src) == null, "Invalid version");
        Require((e with { Installed = "0.0.1" }).Update, "Older version");
        Require(!(e with { Installed = "99.0.0" }).Update, "Newer version");
        Require((e with { Installed = a.Version }).CanUninstall, "Uninstall");
        if (args is ["--downloads"])
        {
            await package.WithInstallerAsync(e, "embedded", _ => { }, default, path =>
            {
                var product = package.VerifyMsi(path,a.Version);
                Console.WriteLine($"{a.Id} {a.Version} verified download {product}");
                return Task.FromResult(true);
            });
        }
        if (args is ["--inspect", var folder, ..] && (args.Length == 2 || args[2] == a.Id))
        {
            var installed = package.Registered();
            var msi = Path.Combine(folder, $"{package.Folder}-{a.Version}-x64.msi");
            var code = package.VerifyMsi(msi, a.Version);
            Require(installed?.Code == code && installed.Version == a.Version && File.Exists(package.Executable), "Registration mismatch "+a.Id);
            Console.WriteLine($"{a.Id} {installed!.Version} registration and MSI match");
        }
    }
    Console.WriteLine("Official sources, executable names, versions and state passed.");
    if (args is ["--lifecycle"]) await Lifecycle.Run(qa.FullName);
}
finally { qa.Delete(true); }
