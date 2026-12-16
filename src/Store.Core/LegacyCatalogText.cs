namespace Jirka.Store;

// Older manifests contain only Czech text. Match the exact source copy so a new description
// from GitHub can never be hidden by an outdated local translation. New manifests use nameEn
// and descriptionEn directly, including when loaded from the offline cache.
internal static class LegacyCatalogText
{
    internal static string Translate(string text) => text switch
    {
        "Naučit domácnost" =>
            "Teach Your Home",
        "AI přehled" =>
            "AI Overview",
        "Automatická oprava NTFS" =>
            "Automatic NTFS Repair",
        "Jirka Store pro Android" =>
            "Jirka Store for Android",
        "Jirka Store pro Windows" =>
            "Jirka Store for Windows",
        "Jirka Store pro Linux" =>
            "Jirka Store for Linux",
        "Jirka Store pro macOS" =>
            "Jirka Store for macOS",
        "ESP32-S3 Úkoly" =>
            "ESP32-S3 Tasks",
        "ESP Termostat" =>
            "ESP Thermostat",
        "ESP Termostat Solo" =>
            "ESP Thermostat Solo",
        "Immich Expander pro Linux" =>
            "Immich Expander for Linux",
        "Immich Expander pro Mac" =>
            "Immich Expander for Mac",
        "Z-Lamp pro Android" =>
            "Z-Lamp for Android",
        "Stahujte videa do fronty, organizujte knihovnu a přehrávejte soubory na jednom místě. Přenosná verze pro Windows x64." =>
            "Queue video downloads, organize your library and play files in one place. Portable for Windows x64.",
        "Hlídejte teplotu procesoru a baterie. Výkon notebooku můžete přizpůsobit tomu, jak se právě zahřívá. Zkušební verze pro Windows x64." =>
            "Monitor CPU and battery temperatures and adjust your laptop’s performance as it heats up. Preview for Windows x64.",
        "Převeďte videa z Immichu na počítači s Windows pomocí CPU nebo GPU. Po stažení spusťte průvodce a propojte počítač s doplňkem v Home Assistantu." =>
            "Transcode Immich videos on Windows using the CPU or GPU. Run the setup wizard to connect your computer to the Home Assistant add-on.",
        "Přidejte do FreeCADu pás karet, strom modelu a časovou osu. Doplněk vyžaduje samostatnou instalaci FreeCADu." =>
            "Add a ribbon, a model tree and a timeline to FreeCAD. Install FreeCAD separately before using this extension.",
        "Pište v LaTeXu a sledujte vedle editoru náhled PDF. O-Leaf kompiluje dokumenty lokálně pomocí XeLaTeXu." =>
            "Write LaTeX with a live PDF preview beside the editor. O-Leaf compiles your documents locally using XeLaTeX.",
        "Přidejte odkazy z FastShare do fronty a pokračujte ve sledování filmů tam, kde jste skončili." =>
            "Queue FastShare links and resume watching movies where you left off.",
        "Propojte poznámky, úkoly a projekty v interaktivní mapě. Přepínejte mezi přehledem ve 2D a prostorovým zobrazením." =>
            "Connect notes, tasks and projects on an interactive map. Switch between 2D and 3D views.",
        "Vytvářejte nabídky a faktury ve vlastních šablonách, exportujte je do PDF a zálohujte data." =>
            "Create quotes and invoices from your own templates, export PDFs and back up your data.",
        "Rozdělte převod videí z Immichu mezi připojené počítače. Tato část spravuje frontu na straně Home Assistantu." =>
            "Share Immich video transcoding across connected computers. This add-on manages the queue in Home Assistant.",
        "Otevírejte weby z bočního panelu Home Assistantu. Ukládejte stránky pro práci offline a hostujte vlastní projekty." =>
            "Open websites from the Home Assistant sidebar, save pages for offline use and host your own projects.",
        "Plánujte zapínání a vypínání zařízení podle dne, data, východu nebo západu slunce." =>
            "Schedule devices to turn on or off by weekday, date, sunrise or sunset.",
        "Naučte hlasového asistenta povely pro osvětlení v jednotlivých místnostech." =>
            "Teach your voice assistant how to control lighting in each room.",
        "Sledujte zbývající kvóty a historii spotřeby AI služeb přes OmniRoute." =>
            "Track remaining quotas and review AI service usage through OmniRoute.",
        "Sledujte využití paměti jednotlivých doplňků a nastavte pro ně limity operační a odkládací paměti." =>
            "Monitor memory usage by add-on and set individual RAM and swap limits.",
        "Plánujte publikování fotografií z fronty na Instagram pomocí kalendáře Home Assistantu." =>
            "Schedule queued photos for Instagram from your Home Assistant calendar.",
        "Při startu zkontrolujte vybrané disky NTFS a podle potřeby spusťte opravu. Předem zálohujte důležitá data." =>
            "Check selected NTFS drives on startup and repair them if necessary. Back up important files first.",
        "Sestavujte projekty Zephyr na Raspberry Pi a spusťte je v QEMU přímo z prohlížeče." =>
            "Build Zephyr projects on a Raspberry Pi and run them in QEMU from your browser.",
        "Experimentální modelování na tabletu s Androidem 10 a novějším. Vydání 0.1.0-alpha.2 má přibližně 150 MB." =>
            "Experimental modeling on tablets running Android 10 or later. Release 0.1.0-alpha.2 is about 150 MB.",
        "Připravte prostředí Zephyr v Termuxu bez rootu. Instalaci dokončíte na zařízení s alespoň 12 GiB volného místa." =>
            "Set up Zephyr in Termux without root access. Finish the installation on a device with at least 12 GiB of free space.",
        "Aplikace pro telefon i tablet s Androidem 9 a novějším. Obchod nabídne vlastní aktualizaci a ověří balíček. Instalaci potvrdíte v Androidu." =>
            "For phones and tablets running Android 9 or later. The Store offers updates and verifies the package. Confirm installation in Android.",
        "Připojte desku přes USB a nahrajte firmware z podporovaného prohlížeče. Vyberte soubor určený pro vaši desku." =>
            "Connect your board over USB and flash firmware in a supported browser. Choose the file for your specific board.",
        "Přenosný obchod pro Windows 10 a 11. Vyberte si Dok nebo Pracovní stůl. Oba vzhledy sdílejí knihovnu i oblíbené aplikace. Po potvrzení se obchod sám aktualizuje a znovu spustí." =>
            "Portable app store for Windows 10 and 11. Dock and Workspace share your library and favorites. Confirm an update to install it and reopen the Store.",
        "Katalog aplikací pro Linux. Vyberte si balíček pro x64 nebo ARM64 podle svého počítače. Archiv rozbalte a spusťte JirkaStore. Po potvrzení se obchod sám aktualizuje a znovu spustí." =>
            "Browse apps for Linux. Choose x64 or ARM64, extract the archive and run JirkaStore. Confirm an update to install it and reopen the Store.",
        "Katalog aplikací pro Mac s čipem Apple nebo procesorem Intel. Stáhněte archiv pro svůj Mac a rozbalte aplikaci Jirka Store. Po potvrzení se obchod sám aktualizuje a znovu spustí." =>
            "Browse apps on Apple silicon and Intel Macs. Download the matching archive and extract Jirka Store. Confirm an update to install it and reopen the Store.",
        "Diagnostika okolních sítí Wi-Fi, síly signálu a síťového adaptéru. Veřejný balíček zatím není k dispozici." =>
            "Inspect nearby Wi-Fi networks, signal strength and your wireless adapter. A public package is not yet available.",
        "Seznam úkolů pro ESP32-S3. Instalační firmware zatím není k dispozici." =>
            "A task list for the ESP32-S3. Installable firmware is not yet available.",
        "Experimentální dvojice řídicích jednotek s vlastními teplotními sondami." =>
            "Two experimental controllers with their own temperature probes.",
        "Ovládání světelného řetězu, efektů, jasu a časového plánu z webu a přes MQTT." =>
            "Control string lights, effects, brightness and schedules from the web or over MQTT.",
        "Návrhy a technické kreslení ve 2D i 3D. Komunitní sestavení 0.9.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Design and draft in 2D and 3D. Community build 0.9.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Instalace, aktualizace a spouštění celé sady. Komunitní sestavení 1.0.2. Android 10+ (API 29), libovolná architektura." =>
            "Install, update and launch the entire suite. Community build 1.0.2. Android 10+ (API 29), all architectures.",
        "Tvorba a přehrávání prezentací. Komunitní sestavení 0.8.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Create and present slideshows. Community build 0.8.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Sazba, publikace a vícestránkové návrhy. Komunitní sestavení 0.9.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Design page layouts and publish multi-page documents. Community build 0.9.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Kulatý dotykový displej s animovanýma očima, hodinami, BLE a hlasovým ovládáním přes Assist." =>
            "A round touchscreen with animated eyes, a clock, BLE and voice control via Assist.",
        "Dvě rádiové stanice posílají zprávy a soubory bez internetu." =>
            "Two radios exchange messages and files without an internet connection.",
        "Jediná deska TTGO T-Display se dvěma sondami, webovým přehledem a MQTT." =>
            "A single TTGO T-Display board with two probes, a web dashboard and MQTT.",
        "Pohyblivá grafika a vizuální efekty. Komunitní sestavení 0.12.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Create motion graphics and visual effects. Community build 0.12.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Střih videa a práce s časovou osou. Komunitní sestavení 0.9.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Edit videos on a timeline. Community build 0.9.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Tabulky, výpočty a práce s daty. Komunitní sestavení 0.8.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Create spreadsheets, run calculations and work with data. Community build 0.8.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Infračervený ovladač s virtuálními tlačítky, Wi-Fi a MQTT." =>
            "An infrared remote with virtual buttons, Wi-Fi and MQTT.",
        "Převod videa z Immichu na počítači s Linuxem. Stáhněte balíček pro Linux a propojte klienta se serverem v Home Assistantu." =>
            "Transcode Immich videos on Linux. Download the Linux package and connect the client to the Home Assistant server.",
        "Převod videa z Immichu na Macu. Vyberte balíček pro macOS a propojte klienta s doplňkem v Home Assistantu." =>
            "Transcode Immich videos on your Mac. Choose the macOS package and connect the client to the Home Assistant add-on.",
        "Vývojová verze 5.0.1-dev.46 s oddělenými daty pro zkoušení nových funkcí. Pro běžný provoz použijte stabilní Knowledge Atlas." =>
            "Development build 5.0.1-dev.46 keeps test data separate. For everyday use, choose the stable Knowledge Atlas release.",
        "Úpravy RAW fotografií a fotografická knihovna. Komunitní sestavení 0.9.2-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Process RAW images and manage your photo library. Community build 0.9.2-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Čtení a úpravy PDF dokumentů. Komunitní sestavení 0.9.2-tablet2. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Read and edit PDF documents. Community build 0.9.2-tablet2. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Úpravy fotografií, malování a vrstvy. Komunitní sestavení 0.10.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Edit photos, paint and work with layers. Community build 0.10.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Nahrávání, střih a mixování zvuku. Komunitní sestavení 0.9.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Record, edit and mix audio. Community build 0.9.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Vektorová grafika a ilustrace. Komunitní sestavení 0.13.2-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Draw vector graphics and illustrations. Community build 0.13.2-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Textové dokumenty a jejich formátování. Komunitní sestavení 0.8.1-touch1. Android 9+ (API 28), pouze ARM64 (arm64-v8a)." =>
            "Write and format text documents. Community build 0.8.1-touch1. Android 9+ (API 28), ARM64 only (arm64-v8a).",
        "Starší fronta stahování pro stávající instalace. Pro nové instalace doporučujeme FastShare Play." =>
            "Legacy download queue for existing installations. For new installations, choose FastShare Play.",
        "Koordinátor Zigbee světel, brána Wi-Fi/BLE a klient pro Android. Verze koordinátoru je 2.7.1, brány Wi-Fi/BLE 2.10.4." =>
            "Zigbee lighting coordinator, Wi-Fi/BLE bridge and Android client. Coordinator version 2.7.1 and Wi-Fi/BLE bridge version 2.10.4.",
        "Mobilní ovládání Zigbee světel přes bránu Z-Lamp. Zdrojový kód klienta v Kotlinu pro Android 8 a novější. Hotové APK není součástí projektu." =>
            "Control Zigbee lights through the Z-Lamp bridge. Kotlin source code for Android 8 or later. No prebuilt APK is included.",
        "Spouštěj aplikace z abecedního seznamu, dlaždic nebo pohyblivých pláství. Oblíbené můžeš rozbalit a seřadit tažením. Widgety na ploše otevřou vybraný pohled. Funguje offline na telefonech a tabletech s Androidem 8 nebo novějším." =>
            "Launch apps from an alphabetical list, tiles or a moving honeycomb. Expand favorites and drag to reorder them. Home screen widgets open your chosen view. Works offline on phones and tablets running Android 8 or later.",
        "Najdi aplikaci podle názvu nebo barvy ikony. Plástve seskupí podobné ikony nebo je rozloží do barevného kruhu. V Abecedě a Dlaždicích stačí klepnout na písmeno nebo táhnout po liště. Widgety otevřou vybraný pohled. Funguje offline na Androidu 8 a novějším." =>
            "Find apps by name or icon color. Honeycomb groups similar icons or arranges them in a color wheel. In Alphabet and Tiles, tap a letter or drag along the index. Widgets open the selected view. Works offline on Android 8 or later.",
        _ => text
    };
}
