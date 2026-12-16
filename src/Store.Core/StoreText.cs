namespace Jirka.Store;

/// <summary>The language selected by the user. Package metadata and saved data stay unchanged.</summary>
public static class StoreText
{
    static volatile string language = "cs";
    public static string Language
    {
        get => language;
        set => language = value is "cs" or "en" ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
    public static bool English => language == "en";
    public static string T(string cs, string en) => English ? en : cs;

    internal static string Display(string original, string? translation)
    {
        if (!English) return original;
        return !string.IsNullOrWhiteSpace(translation) ? translation : LegacyCatalogText.Translate(original);
    }
}
