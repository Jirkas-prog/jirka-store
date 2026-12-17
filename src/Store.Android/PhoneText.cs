using static Jirka.Store.StoreText;

namespace Jirka.Store.AndroidApp;

// Android-specific labels are resolved on demand. A saved catalog always keeps its original metadata.
internal static class PhoneText
{
    internal const string Preferences = "store-ui";
    internal const string LanguageKey = "language";
    internal static bool Supported(string? code) => code is "en" or "cs";

    internal static string Checking => T("Hledám aktualizace…", "Checking for updates…");
    internal static string Incomplete => T("Katalog načten. Kontrola vydání na GitHubu se nezdařila.",
        "Catalog loaded. Could not check GitHub for new releases.");
    internal static string Refreshed => T("Katalog obnoven", "Catalog updated");
    internal static string OfflineCopyFailed => T("Načteno. Nepodařilo se uložit kopii pro režim offline.",
        "Catalog loaded. Could not save a copy for offline use.");
    internal static string LoadingCancelled => T("Načítání zrušeno.", "Loading canceled.");
    internal static string UseSaved => T("Zdroj je nedostupný nebo neplatný. Ponechána poslední dostupná verze katalogu.",
        "The source is unavailable or invalid. Showing the last available catalog.");
    internal static string NoCatalog => T("Katalog není dostupný. Zkontrolujte připojení nebo adresu zdroje.",
        "Catalog unavailable. Check your connection or the catalog URL.");

    internal static string Version(string number) => T("Verze ", "Version ") + number;

    internal static string Install => T("Instalovat", "Install");

    internal static string Update => T("Aktualizovat", "Update");

    internal static string NoLauncher => T("Aplikaci nelze spustit přímo.", "This app cannot be opened directly.");
    internal static string OpenLink => T("Otevřít odkaz", "Open link");

    internal static string BadSignature => T("Nepodařilo se ověřit podpis aplikace.", "Could not verify the app signature.");
    internal static string MissingSignature => T("Chybí podpis aplikace.", "The app signature is missing.");
    internal static string InvalidPackage => T("Stažený soubor není platné podepsané APK.", "The downloaded file is not a valid signed APK.");
    internal static string WrongPackage => T("Identita nebo verze APK nesouhlasí s katalogem.",
        "The APK identity or version does not match the catalog.");
    internal static string CurrentVersionUnknown => T("Nepodařilo se ověřit místní verzi.", "Could not verify the installed version.");
    internal static string AlreadyInstalled => T("Stejná nebo novější verze je již nainstalovaná.",
        "This version or a newer one is already installed.");
    internal static string SignerMismatch => T("Podpis aktualizace se liší od nainstalované aplikace. Aktualizace byla zastavena.",
        "The update signature differs from the installed app signature. The update was stopped.");
    internal static string AllowStore => T("Povolte instalace z Jirka Store a vraťte se do obchodu.",
        "Allow installs from Jirka Store, then return to the store.");
    internal static string InstallRestricted => T(
        "Android instalaci nepovolil. Zkontrolujte oprávnění k instalaci z tohoto zdroje a případná omezení správce zařízení. Na Samsungu může instalaci blokovat také Automatické blokování.",
        "Android did not allow installation. Check the install permission for this source and any device policies. Samsung Auto Blocker can also prevent installation.");
    internal static string Preparing => T("Připravuji stažení…", "Preparing download…");
    internal static string KeepOpen => T("Instalaci spusťte znovu s otevřeným obchodem.", "Keep the store open and start the installation again.");
    internal static string ConfirmUpdate => T("Potvrďte aktualizaci v Androidu. Pak případně klepněte na „Otevřít“ nebo na ikonu Jirka Store.",
        "Confirm the update in Android. Then tap Open or the Jirka Store icon if needed.");
    internal static string ConfirmInstall => T("Balíček ověřen. Dokončete instalaci v systémovém dialogu Androidu.",
        "Package verified. Finish installing in the Android system dialog.");
    internal static string InstallerResult(long installed, long requested) => installed >= requested && requested > 0
        ? T("Instalace dokončena.", "Installation complete.")
        : T("Instalace zatím není potvrzena. Stav najdete na kartě aplikace.",
            "Installation hasn't been confirmed yet. Check the app card for its status.");
    internal static string Cancelled => T("Stahování zrušeno.", "Download canceled.");
    internal static string UpdateTitle => T("Nová verze Jirka Store", "New version of Jirka Store");
    internal static string Later => T("Později", "Later");
    internal static string Wait => T("Počkejte na dokončení právě probíhající akce.", "Please wait for the current operation to finish.");
    internal static string ChangeSource => T("Změnit zdroj katalogu?", "Change catalog source?");
    internal static string CustomWarning => T("Pokračujte pouze v případě, že tomuto zdroji důvěřujete.",
        "Continue only if you trust this source.");
    internal static string LoadSource => T("Načíst katalog", "Load catalog");
    internal static string VerifyPackage => T("Jirka Store ověří stažený balíček. Instalaci potvrdíte v Androidu.",
        "Jirka Store will verify the downloaded package. Android will ask you to confirm installation.");
    internal static string BadAddress => T("Neplatná adresa HTTPS.", "Invalid HTTPS URL.");
    internal static string CancelAction => T("Zrušit", "Cancel");
    internal static string UpdateQuestion(string version) => T(
        $"Chcete stáhnout a nainstalovat Jirka Store {version}?\n\n" +
        "Android vás požádá o potvrzení instalace. Při prvním použití může být potřeba povolit instalace z Jirka Store.\n\n" +
        "Po aktualizaci může být nutné klepnout na „Otevřít“ nebo na ikonu obchodu.",
        $"Download and install Jirka Store {version}?\n\n" +
        "Android will ask you to confirm installation. You may first need to allow installs from Jirka Store.\n\n" +
        "After the update, you may need to tap Open or the store icon.");
    internal static string UpdateFailed => T("Aktualizace se nezdařila.", "Update failed.");
    internal static string NotStarted => T("Aktualizace se nespustila. Na kartě Jirka Store ji můžete spustit znovu.",
        "The update did not start. You can try again from the Jirka Store card.");
    internal static string Updated(string? version) => T($"Jirka Store byl aktualizován na verzi {version}.",
        $"Jirka Store was updated to version {version}.");
    internal static string BadApk => T("Neplatný soubor APK.", "Invalid APK file.");
    internal static string ReadOnly => T("Pouze čtení.", "Read-only access.");
    internal static string NoHandler => T("V zařízení chybí aplikace, která tuto akci umí otevřít.",
        "No app on this device can handle this action.");
    internal static string Failure(Exception error) => error switch
    {
        InvalidDataException or InvalidOperationException => error.Message,
        HttpRequestException => T("Stažení se nezdařilo. Zkontrolujte připojení a zkuste to znovu.",
            "Download failed. Check your connection and try again."),
        UnauthorizedAccessException or IOException => T("Nelze načíst nebo uložit soubor. Zkontrolujte volné místo a oprávnění.",
            "Could not read or save the file. Check available storage and permissions."),
        _ => T("Akci se nepodařilo dokončit. Zkuste to znovu.", "Could not complete the action. Please try again.")
    };
}
