using Jirka.Store;

namespace Jirka.Store.AndroidApp;

// A custom feed can contain third-party APKs, but cannot replace the Store itself.
internal static class StoreUpdate
{
    internal const string Package = "cz.jirkas.store";
    const string Project = "https://github.com/Jirkas-prog/jirka-store";

    internal static bool IsUpgrade(long installed, long offered) => installed > 0 && offered > installed;
    internal static bool CanResumePermission(long now, long deadline, bool allowed) => allowed && now <= deadline;

    internal static bool IsOfficial(StoreApp app, string source) =>
        source == CatalogIO.DesktopSource && app.Id == "jirka-store-android" &&
        app.Kind == "apk" && app.Category == "android" && app.PackageName == Package &&
        app.SourceRepo == "jirka-store" && app.Repository?.TrimEnd('/') == Project &&
        app.Url == $"{Project}/releases/download/v{app.Version}/JirkaStore.apk" &&
        app.Sha256 is { Length: 64 } && app.Sha256.All(System.Uri.IsHexDigit);

    internal static StoreApp? FreshOffer(Catalog baseline, Catalog refreshed, string source)
    {
        var row = refreshed.Apps.FirstOrDefault(a => IsOfficial(a, source));
        // Merge keeps the previous object when this repository times out or rolls back.
        return row != null && !baseline.Apps.Any(previous => ReferenceEquals(previous, row)) ? row : null;
    }
}
