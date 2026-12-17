using System.Text.Json;
using System.Text.RegularExpressions;
using Jirka.Store;

namespace Jirka.Store.AndroidApp;

// Typed messages only. The page never supplies a package path, intent, script or a download URL.
internal sealed record AppCard(string Id, string Name, string Description, string Kind, string Version,
    string Installed, bool Update, bool Self, bool Repository, string Icon = "", string Shot = "");
internal sealed record PageState(string Lang, string Skin, int Wall, string[] Favorites, string Source,
    string Version, List<AppCard> Apps, bool ReduceMotion, string MotionStyle);
internal readonly record struct PageCommand(string Name, string Value);

internal static class PhoneBridge
{
    internal const string Origin = "https://store.invalid/";
    const string Prefix = "jirkastore://ui/";
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    internal static bool IsId(string? value) => value != null && Regex.IsMatch(value, @"\A[a-z][a-z0-9-]{0,63}\z");
    internal static bool IsMotionStyle(string? value) => value is "flow" or "cards" or "cube" or "wave";
    internal static string RestoreMotionStyle(string? saved) => IsMotionStyle(saved) ? saved! : "flow";
    internal static bool IsSkin(string? value) => value is "dock" or "desk";
    internal static bool IsBootstrap(string? value) => value == Origin ||
        value?.StartsWith("data:text/html;", StringComparison.OrdinalIgnoreCase) == true ||
        value?.StartsWith("data:text/html,", StringComparison.OrdinalIgnoreCase) == true;
    internal static bool IsEmbeddedImageOrFont(string value) =>
        value.StartsWith("data:image/png;base64,", StringComparison.Ordinal) ||
        value.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal) ||
        value.StartsWith("data:image/webp;base64,", StringComparison.Ordinal) ||
        value.StartsWith("data:font/woff2;base64,", StringComparison.Ordinal) ||
        value.StartsWith("data:font/woff;base64,", StringComparison.Ordinal);
    internal static bool IsHttps(string? value) => value is { Length: > 0 and <= 2048 } &&
        !value.Any(ch => char.IsControl(ch) || char.IsWhiteSpace(ch) || ch == '\\' || ch == '\uFFFD') &&
        Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host.Length > 0 &&
        u.UserInfo.Length == 0 && u.IsWellFormedOriginalString();

    internal static bool TryParse(string? url, out PageCommand command)
    {
        command = default;
        if (url == null || url.Length > 8192 || !url.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        int split = url.IndexOf("?value=", Prefix.Length, StringComparison.Ordinal);
        string name = split < 0 ? url[Prefix.Length..] : url[Prefix.Length..split];
        string encoded = split < 0 ? "" : url[(split + 7)..];
        if (!Regex.IsMatch(encoded, @"\A(?:[a-zA-Z0-9._!~*'()-]|%[a-fA-F0-9]{2})*\z")) return false;
        string value = Uri.UnescapeDataString(encoded);
        bool valid = name switch
        {
            "language" => PhoneText.Supported(value),
            "skin" => IsSkin(value),
            "motionStyle" => IsMotionStyle(value),
            "wall" => value is "0" or "1" or "2",
            "favorite" or "install" or "open" or "project" => IsId(value),
            "source" => IsHttps(value) && !value.Contains('#'),
            "refresh" or "cancel" or "exit" => value.Length == 0,
            _ => false
        };
        if (valid) command = new PageCommand(name, value);
        return valid;
    }

    // Keep the default HTML-safe encoder. Argument values cannot introduce executable JavaScript.
    internal static string State(PageState state) => "window.storeState(" + JsonSerializer.Serialize(state, Json) + ")";
    internal static string Progress(string text, bool busy) =>
        "window.storeProgress(" + JsonSerializer.Serialize(text) + "," + JsonSerializer.Serialize(busy) + ")";
    internal static string Notice(string text) => "window.storeNotice(" + JsonSerializer.Serialize(text) + ")";
    internal static string Media(string id, string icon, string shot) =>
        "window.storeMedia(" + JsonSerializer.Serialize(id) + "," + JsonSerializer.Serialize(icon) + "," + JsonSerializer.Serialize(shot) + ")";

    internal static string Compose(Func<string, string> text, Func<string, byte[]> asset)
    {
        var html = text("ui/index.html").Replace("/*STORE_CSS*/", text("ui/store.css"), StringComparison.Ordinal)
            .Replace("/*STORE_JS*/", text("ui/store.js"), StringComparison.Ordinal);
        for (int i = 0; i < 3; i++)
            html = html.Replace($"%%WALL{i}%%", Convert.ToBase64String(asset($"ui/tone-{i}.jpg")), StringComparison.Ordinal);
        return html.Replace("%%MARK%%", Convert.ToBase64String(asset("media/jirka-store-android.png")), StringComparison.Ordinal);
    }
}
