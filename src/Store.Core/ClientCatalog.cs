namespace Jirka.Store;

// Keep the publisher's source catalog intact. Preserve object identity so clients can
// distinguish a newly fetched listing from the exact entry retained after a timeout.
public static class ClientCatalog
{
    public static string StoreId(string category) => category switch
    {
        "pc" => "jirka-store-windows",
        "linux" => "jirka-store-linux",
        "macos" => "jirka-store-macos",
        "android" => "jirka-store-android",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    public static Catalog ForClient(this Catalog catalog, string category)
    {
        CatalogIO.Validate(catalog);
        var storeId = StoreId(category);
        return catalog with
        {
            Apps = catalog.Apps.Where(app => app.Category == category
                && (app.Id is not ("jirka-store-windows" or "jirka-store-linux" or "jirka-store-macos" or "jirka-store-android")
                    || app.Id == storeId)).ToList()
        };
    }
}
