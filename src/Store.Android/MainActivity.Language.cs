using Android.App;
using Android.Content;
using Jirka.Store;
using L = Jirka.Store.AndroidApp.PhoneText;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    string language = "", skin = "";
    int wall;
    string motionStyle = "flow";
    HashSet<string> favorites = new(StringComparer.Ordinal);
    ISharedPreferences Settings => GetSharedPreferences(L.Preferences, FileCreationMode.Private)!;
    bool Configured => L.Supported(language) && PhoneBridge.IsSkin(skin);

    internal static bool RestoreLanguage(Context context)
    {
        var saved = context.GetSharedPreferences(L.Preferences, FileCreationMode.Private)!.GetString(L.LanguageKey, null);
        if (!L.Supported(saved)) return false;
        StoreText.Language = saved!;
        return true;
    }

    void LoadPreferences()
    {
        if (RestoreLanguage(this)) language = StoreText.Language;
        string? selected = Settings.GetString("skin", null);
        // A migrated profile might have a layout but no language. The page asks
        // for language first, then resumes the saved layout without overwriting it.
        skin = PhoneBridge.IsSkin(selected) ? selected! : "";
        motionStyle = PhoneBridge.RestoreMotionStyle(Settings.GetString("motionStyle", null));
        wall = Math.Clamp(Settings.GetInt("wall", 0), 0, 2);
        favorites = new HashSet<string>((Settings.GetStringSet("favorites", null) ?? Array.Empty<string>())
            .Where(PhoneBridge.IsId), StringComparer.Ordinal);
        string? url = GetPreferences(FileCreationMode.Private)!.GetString("catalog", CatalogIO.DesktopSource);
        source = PhoneBridge.IsHttps(url) && url != CatalogIO.DefaultSource ? url! : CatalogIO.DesktopSource;
    }

    void StorePreference(PageCommand command)
    {
        var edit = Settings.Edit()!;
        switch (command.Name)
        {
            case "language":
                language = StoreText.Language = command.Value;
                edit.PutString(L.LanguageKey, language);
                pendingProgress = busy ? L.Checking : "";
                break;
            case "skin":
                skin = command.Value;
                edit.PutString("skin", skin);
                ApplyBars();
                break;
            case "motionStyle":
                motionStyle = command.Value;
                edit.PutString("motionStyle", motionStyle);
                break;
            case "wall":
                wall = command.Value[0] - '0';
                edit.PutInt("wall", wall);
                break;
            case "favorite":
                if (!favorites.Add(command.Value)) favorites.Remove(command.Value);
                edit.PutStringSet("favorites", favorites.ToArray());
                break;
            default: return;
        }
        edit.Apply();
        if (!started) EnterStore();
        else Render();
    }

    static string ErrorText(Exception error) => error is ActivityNotFoundException ? L.NoHandler : L.Failure(error);
}
