using System.Reflection;
using System.Text.Json;
using Jirka.Store;
using Jirka.Store.AndroidApp;
using L = Jirka.Store.AndroidApp.PhoneText;

int passed = 0;
void Check(bool ok, string step)
{
    if (!ok) throw new InvalidOperationException(step);
    passed++;
}

Check(new string?[] { null, "", "EN", "de", "cs-CZ" }.All(code => !L.Supported(code)), "Missing or invalid choice requires a language prompt");
Check(L.Supported("en") && L.Supported("cs"), "Both explicit choices are supported");

var labels = typeof(L).GetProperties(BindingFlags.NonPublic | BindingFlags.Static)
    .Where(property => property.PropertyType == typeof(string)).ToList();
Check(labels.Count >= 30, "Static UI label coverage");
Dictionary<string, string> Read(string language)
{
    StoreText.Language = language;
    return labels.ToDictionary(p => p.Name, p => (string)p.GetValue(null)!);
}
var cs = Read("cs");
var en = Read("en");
foreach (var key in cs.Keys)
{
    Check(!string.IsNullOrWhiteSpace(cs[key]) && !string.IsNullOrWhiteSpace(en[key]) && en[key] != cs[key], key);
}
var sample = new StoreApp
{
    Id = "sample", Name = "Zkušební název", NameEn = "Sample app", Description = "Český text",
    DescriptionEn = "English description", PackageName = "org.example.demo", Version = "2.3.4", VersionCode = 17
};
var original = JsonSerializer.Serialize(sample, CatalogIO.Json);
foreach (string language in new[] { "en", "cs", "en" })
{
    StoreText.Language = language;
    var english = language == "en";
    Check(sample.DisplayName == (english ? "Sample app" : sample.Name), "Displayed app name");
    Check(sample.DisplayDescription == (english ? "English description" : sample.Description), "Displayed description");
    Check(L.UpdateQuestion(sample.Version).Contains(english ? "Download and install Jirka Store 2.3.4?" : "nainstalovat Jirka Store 2.3.4?"), "Confirmation version");
    Check(L.Version(sample.Version) == (english ? "Version 2.3.4" : "Verze 2.3.4") && L.Updated(sample.Version).Contains("2.3.4"), "Version labels");
    Check(L.Failure(new InvalidDataException(L.SignerMismatch)) == L.SignerMismatch, "Signature error");
    Check(L.InstallerResult(5, 5) == (english ? "Installation complete." : "Instalace dokončena."), "Installer accepted");
    Check(L.InstallerResult(4, 5).Contains(english ? "hasn't been confirmed" : "není potvrzena"), "Installer dismissed");
    Check(L.InstallerResult(0, 5) == L.InstallerResult(4, 5), "No false success on canceled first install");
    Check(L.InstallerResult(6, 5) == L.InstallerResult(5, 5), "A newer version is already present");
    Check(L.Failure(new IOException("raw")).Contains(english ? "storage" : "volné místo"), "Local storage error");
    Check(L.Failure(new HttpRequestException("raw")).Contains(english ? "connection" : "připojení"), "Download error");
    Check(!L.Failure(new Exception("raw")).Contains("raw"), "Do not expose framework diagnostics");
    Check(JsonSerializer.Serialize(sample, CatalogIO.Json) == original, "Language change preserves package metadata");
}
using var seed = Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog.json")!;
var mobile = JsonSerializer.Deserialize<Catalog>(seed, CatalogIO.Json)!.Apps.Where(a => a.Category == "android").ToList();
Check(mobile.Count > 0, "Default catalog contains Android apps");
var store = mobile.Single(a => a.Id == "jirka-store-android");
Check(StoreUpdate.IsOfficial(store, CatalogIO.DesktopSource), "Official offline Store entry");
Check(!StoreUpdate.IsOfficial(store, "https://example.org/catalog.json"), "No self-update from a custom feed");
Check(StoreUpdate.IsUpgrade(4, 5) && !StoreUpdate.IsUpgrade(5, 4) && !StoreUpdate.IsUpgrade(5, 5) &&
      !StoreUpdate.IsUpgrade(0, 5), "1.0.3 to 1.0.4 is an upgrade, never downgrade or reinstall");
Check(StoreUpdate.CanResumePermission(10, 20, true) && !StoreUpdate.CanResumePermission(10, 20, false) &&
      !StoreUpdate.CanResumePermission(21, 20, true), "Do not repeat a denied or expired installation");
foreach (var app in mobile)
{
    StoreText.Language = "cs";
    Check(app.DisplayName == app.Name && app.DisplayDescription == app.Description, "Original text: " + app.Id);
    StoreText.Language = "en";
    Check(!string.IsNullOrWhiteSpace(app.DisplayName) && !string.IsNullOrWhiteSpace(app.DisplayDescription)
        && app.DisplayDescription != app.Description, "English catalog text: " + app.Id);
}
const string prefix = "jirkastore://ui/";
foreach (var (name, value) in new (string, string)[] {
    ("language", "cs"), ("language", "en"), ("skin", "desk"), ("skin", "dock"), ("wall", "0"), ("wall", "2"),
    ("install", "jirka-store-android"), ("open", "cadcraft"), ("project", "z-lamp-android"), ("favorite", "wordcraft"),
    ("refresh", ""), ("cancel", ""), ("exit", ""), ("source", CatalogIO.DesktopSource), ("source", "https://example.org/catalog.json?a=1&b=2") })
{
    string url = prefix + name + "?value=" + Uri.EscapeDataString(value);
    Check(PhoneBridge.TryParse(url, out var command) && command.Name == name && command.Value == value, "Supported message " + name);
}
foreach (string raw in new[] {
    "https://store.invalid/", "https://example.org/", "file:///test", "jirkastore://other/exit", "jirkastore://ui.evil/exit",
    prefix + "other?value=test", prefix + "exit?value=yes", prefix + "wall?value=3", prefix + "skin?value=light",
    prefix + "reduceMotion?value=false", prefix + "motion?value=1",
    prefix + "language?value=CS", prefix + "open?value=", prefix + "install?value=app&other=1", prefix + "favorite?value=bad.Id",
    prefix + "install?value=../file", prefix + "refresh?value=a", prefix + "source?value=https://example.org",
    prefix + "source?value=%ZZ", prefix + "open?value=a%0A", prefix + "project?value=a%23frag",
    prefix + "install?value=" + new string('a', 65) })
    Check(!PhoneBridge.TryParse(raw, out _), "Reject unsupported message");
foreach (string source in new[] { "http://example.org", "file:///sample", "data:test", "https://demo@example.org",
    "https://example.org#fragment", "https://example.org/\n", "https://invalid host", "", "https://example.org/" + new string('x', 2049) })
    Check(!PhoneBridge.TryParse(prefix + "source?value=" + Uri.EscapeDataString(source), out _), "Restrict catalog address");
Check(PhoneBridge.IsEmbeddedImageOrFont("data:image/png;base64,AA==") &&
    PhoneBridge.IsEmbeddedImageOrFont("data:image/jpeg;base64,AA==") &&
    PhoneBridge.IsEmbeddedImageOrFont("data:font/woff2;base64,AA==") &&
    !PhoneBridge.IsEmbeddedImageOrFont("data:text/html;base64,AA==") &&
    !PhoneBridge.IsEmbeddedImageOrFont("data:image/svg+xml;base64,AA==") &&
    !PhoneBridge.IsEmbeddedImageOrFont("https://example.org/ui.jpg"), "Local raster media and fonts only");
Check(PhoneBridge.IsBootstrap(PhoneBridge.Origin) && PhoneBridge.IsBootstrap("data:text/html;charset=utf-8,") &&
    !PhoneBridge.IsBootstrap("https://store.invalid.example.org/") && !PhoneBridge.IsBootstrap("https://store.invalid/other") &&
    !PhoneBridge.IsBootstrap(null) && !PhoneBridge.IsBootstrap("file:///index.html"), "App-supplied main document only");
Check(StoreUpdate.IsUpgrade(6, 7) && !StoreUpdate.IsUpgrade(7, 7), "Android 1.0.5 to 1.0.6");
const string special = "Město 'A' & \"B\" </script>\u2028\n";
Check(StoreUpdate.IsUpgrade(5, 6) && !StoreUpdate.IsUpgrade(6, 6), "Android 1.0.4 to 1.0.5");
foreach (var style in new[] { "flow", "cards", "cube", "wave" })
{
    Check(PhoneBridge.TryParse(prefix + "motionStyle?value=" + style, out var cmd) &&
        cmd.Name == "motionStyle" && PhoneBridge.RestoreMotionStyle(cmd.Value) == style, "Remember " + style);
}
foreach (var invalid in new[] { "", "Flow", "spin", "cube%20", "wave%00", "cards&value=cube" })
    Check(!PhoneBridge.TryParse(prefix + "motionStyle?value=" + invalid, out _) &&
        PhoneBridge.RestoreMotionStyle(invalid) == "flow", "Reject invalid motion style");
Check(PhoneBridge.RestoreMotionStyle(null) == "flow", "Default motion on upgrade");
var state = new PageState("cs", "desk", 1, ["sample"], CatalogIO.DesktopSource, "1.0.5",
    [new AppCard("sample", special, special, "apk", "2.3.4", "1.0.0", true, false, true)], ReduceMotion: false, MotionStyle: "cube");
var message = PhoneBridge.State(state);
Check(!message.Contains('<') && !message.Contains('\n') && !message.Contains('\u2028'), "Metadata serialized as escaped JSON");
using var document = JsonDocument.Parse(message["window.storeState(".Length..^1]);
foreach (bool reduced in new[] { false, true, false })
{
    var changed = PhoneBridge.State(state with { ReduceMotion = reduced });
    using var payload = JsonDocument.Parse(changed["window.storeState(".Length..^1]);
    Check(payload.RootElement.GetProperty("motionStyle").GetString() == "cube", "Keep motion choice even when reduced");
    Check(payload.RootElement.GetProperty("reduceMotion").GetBoolean() == reduced, "System motion preference is a boolean");
    Check(payload.RootElement.GetProperty("apps").GetRawText() == document.RootElement.GetProperty("apps").GetRawText(),
        "Motion changes preserve app information");
}
var setup = PhoneBridge.State(state with { Lang = "", Skin = "", Apps = [], ReduceMotion = true });
using var setupDocument = JsonDocument.Parse(setup["window.storeState(".Length..^1]);
Check(setupDocument.RootElement.GetProperty("reduceMotion").GetBoolean(), "Reduced motion also applies before setup");
var card = document.RootElement.GetProperty("apps")[0];
Check(card.GetProperty("name").GetString() == special && card.GetProperty("update").GetBoolean() &&
    card.GetProperty("repository").GetBoolean() && !card.TryGetProperty("url", out _) && !card.TryGetProperty("packageName", out _),
    "Typed metadata preserves Unicode and omits privileged fields");
Check(!PhoneBridge.Progress(special, true).Contains('<') && !PhoneBridge.Notice(special).Contains('<') &&
    !PhoneBridge.Media("sample", special, special).Contains('<'), "All native messages use safe JSON");
var built = PhoneBridge.Compose(p => p switch
{
    "ui/index.html" => "/*STORE_CSS*/ /*STORE_JS*/ %%MARK%%",
    "ui/store.css" => "%%WALL0%% %%WALL1%% %%WALL2%%",
    "ui/store.js" => "local", _ => throw new InvalidOperationException()
}, path => System.Text.Encoding.UTF8.GetBytes(path));
Check(!built.Contains("%%") && !built.Contains("/*STORE") && built.Contains("local") &&
    built.Contains(Convert.ToBase64String("media/jirka-store-android.png"u8)), "Offline page assembly");
byte[] Asset(string name)
{
    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        ?? throw new InvalidOperationException("Missing offline asset " + name);
    using var output = new MemoryStream();
    stream.CopyTo(output);
    return output.ToArray();
}
string TextAsset(string name) => System.Text.Encoding.UTF8.GetString(Asset(name));
string ui = PhoneBridge.Compose(TextAsset, Asset);
Check(!ui.Contains("%%WALL") && !ui.Contains("%%MARK") && !ui.Contains("/*STORE_"), "Actual UI assembled");
Check(ui.Contains("default-src 'none'") && ui.Contains("img-src data:") && ui.Contains("connect-src 'none'") &&
    !ui.Contains("<script src") && !ui.Contains("<iframe"), "Offline content policy");
foreach (string name in new[] { "storeState", "storeProgress", "storeMedia", "storeNotice", "storeBack" })
    Check(ui.Contains("window." + name + " ="), "JS message handler " + name);
Check(ui.Contains(prefix) && ui.Contains("encodeURIComponent(value)") && ui.Contains(CatalogIO.DesktopSource), "Native message and catalog contract");
foreach (string file in new[] { "ui/tone-0.jpg", "ui/tone-1.jpg", "ui/tone-2.jpg", "media/jirka-store-android.png" })
    Check(ui.Contains(Convert.ToBase64String(Asset(file))), "Embedded artwork " + file);
foreach (var app in mobile) Check(PhoneBridge.IsId(app.Id), "App is addressable by UI commands: " + app.Id);
Console.WriteLine($"{passed} checks passed, {labels.Count} native Android labels and {mobile.Count} catalog entries verified in both languages.");
