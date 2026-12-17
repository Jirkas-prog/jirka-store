# Jirka Store

[English](README.md) · [Vybrat zařízení](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/store.cs.md) · [Všechna vydání](https://github.com/Jirkas-prog/jirka-store/releases) · [Katalog](catalog/desktop.json)

Na počítači najdete v jednom katalogu programy pro Windows, Linux a macOS, doplňky pro Home Assistant, aplikace pro Android i nástroje pro ESP32. Na telefonu a tabletu se zobrazují jen aplikace pro Android.

Při prvním spuštění vyberte **Čeština** nebo **English** a pak [vzhled obchodu](docs/previews/welcome.png). Po aktualizaci se obchod zeptá na jazyk, pokud ještě není uložený. Jazyk i vzhled můžete na všech zařízeních měnit v **Nastavení**. Oblíbené položky zůstanou uložené.

## Na počítači

| [Dok](docs/previews/windows.png) | [Pracovní stůl](docs/previews/desk.png) |
| --- | --- |
| [![Dok s filtry, ikonami aplikací a lištou oblíbených](docs/previews/windows.png)](docs/previews/windows.png) | [![Pracovní stůl se seznamem aplikací, kategoriemi a náhledem vpravo](docs/previews/desk.png)](docs/previews/desk.png) |
| Srdíčkem připnete oblíbené aplikace na spodní lištu. Šipkami přepínáte stránky. Vlevo dole si vyberete jednu ze tří tapet. | Vyberte platformu v levém sloupci. Šipkami se posouvejte v seznamu a vpravo uvidíte podrobnosti. |

**Ctrl+K** nebo **⌘K** otevře vyhledávání, **Esc** vás vrátí zpět a **F5** obnoví katalog. Hledat lze i bez diakritiky.

## Na telefonu a tabletu

Jirka Store 1.0.6 pro Android nabízí **Dok** s ikonami a **Pracovní stůl** se seznamem aplikací. Rozhraní běží v místním WebView. Stažení a ověření APK zajišťuje nativní část aplikace. Na ploše hledejte bílou nákupní tašku na fialovém pozadí. Tvar ikony se přizpůsobí spouštěči. Se zapnutými tematickými ikonami může mít taška barvy systému.

Pro telefony i tablety s ARM a Intel, 32bitové i 64bitové, použijte jedno **univerzální APK**. Tato verze opravuje chybu zarovnání instalačního souboru. Pokud starší instalace selhala, stáhněte soubor znovu a otevřete novou kopii. Nainstalovanou aplikaci ponechte, zachováte si tak nastavení. Rozhraní potřebuje funkční a aktuální Android System WebView.

V Doku i na Pracovním stole otevřete **Nastavení → Animace při posouvání**. Vyberte **Plynutí**, **Karty**, **Kostku** nebo **Vlnu**. Tažením zpět otočení stránky zrušíte. Rozjetou stránku můžete znovu chytit prstem. Pokud v Androidu omezíte pohyb, aplikace animace vypne a vaši volbu si zapamatuje.

Po návratu z instalátoru obchod zkontroluje nainstalovanou verzi. Pokud instalaci zrušíte, můžete ji později zopakovat na kartě aplikace. Jazyk i vzhled změníte v **Nastavení**.

[![Jirka Store pro Android ve vzhledech Dok a Pracovní stůl](docs/previews/android-views.cs.jpg)](docs/previews/android-views.cs.jpg)

## Stažení a první spuštění

Balíčky pro počítače obsahují běhové prostředí .NET, katalog pro práci offline a obrázky. Před spuštěním zavřete starší verzi. Stažený soubor porovnejte s [kontrolními součty SHA-256 pro počítače](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/SHA256SUMS.txt).

| Zařízení | Stažení | První spuštění |
| --- | --- | --- |
| Windows 10 nebo 11 x64 | [EXE 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore.exe) · [ZIP s návodem](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Windows-2.3.0.zip) | Pokud jste zvolili ZIP, rozbalte ho. Spusťte `JirkaStore.exe`. |
| Linux x64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-x64-2.3.0.tar.gz) | Rozbalte archiv a z jeho složky spusťte `./bin/JirkaStore`. |
| Linux ARM64 | [tar.gz 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-Linux-arm64-2.3.0.tar.gz) | Použijte stejný příkaz jako pro x64. |
| Mac s čipem Apple | [ARM64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-arm64-2.3.0.zip) | Rozbalte ZIP a otevřete `Jirka Store.app`. |
| Mac s procesorem Intel | [x64 ZIP 2.3.0](https://github.com/Jirkas-prog/jirka-store/releases/download/v2.3.0/JirkaStore-macOS-x64-2.3.0.zip) | Rozbalte ZIP a otevřete `Jirka Store.app`. |
| Telefon nebo tablet s Androidem 7.0 a novějším | [Podepsané APK 1.0.6](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/JirkaStore-Android-1.0.6.apk) · [SHA-256](https://github.com/Jirkas-prog/jirka-store/releases/download/v1.0.6/SHA256SUMS.txt) | Obě zařízení používají stejný soubor. Otevřete ho a potvrďte instalaci v Androidu. |

> Obě sestavení pro Mac mají místní podpis ad hoc. Nemají podpis Apple Developer ID ani notarizaci, takže macOS může spuštění zablokovat.

## Instalace a aktualizace

- **Windows** umí spravovat přenosné aplikace jako WorkFlow Media a CoolTakt. Před aktivací nové verze obchod ověří SHA-256. Původní složka zůstane na disku. Soubory uložené vedle EXE se mezi verzemi automaticky nekopírují. Instalátor Immich Expander se uloží na zvolené místo a spustíte ho samostatně.
- **Linux a macOS** umožňují stáhnout a ověřit balíčky Windows a Androidu pro přenos na jiné zařízení. Instalátory Windows se na těchto systémech nespouštějí. Knihovna může nabídnout novější verzi dříve staženého souboru.
- **Home Assistant** spravuje instalace a aktualizace doplňků. Jednou [přidejte repozitář](https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=https%3A%2F%2Fgithub.com%2FJirkas-prog%2Fhome-assistant-addons), otevřete požadovaný doplněk a potvrďte instalaci v Home Assistantu. [Ukázka detailu O-Leaf](docs/previews/oleaf.png). Webový instalátor ESP32 vyžaduje prohlížeč s podporou Web Serial.
- **Aktualizace samotného obchodu na počítači** od verze 2.2.0 vyžadují jedno potvrzení. Obchod stáhne balíček pro váš systém, porovná jeho velikost i SHA-256 s údaji o stabilním vydání na GitHubu, ověří start nové verze a ukončí původní okno. Pokud nová verze start nepotvrdí, obchod se pokusí obnovit původní kopii. Po volbě **Později** se k nabídce vrátíte v části **Aktualizace**. Pro výměnu potřebujete právo zápisu do složky aplikace. Při přechodu z verze 2.1 nebo starší stáhněte aktuální verzi jednou ručně.
- **Android** od verze 1.0.2 sám nabízí aktualizaci obchodu. Stažené APK porovná se zveřejněným SHA-256. Pak ověří, že identifikátor a podpis odpovídají nainstalované aplikaci a číslo sestavení je vyšší. V systému může být potřeba povolit instalaci z tohoto zdroje, potvrdit instalaci a potom klepnout na **Otevřít**. Ve verzi 1.0.1 otevřete kartu Jirka Store a zvolte aktualizaci.

## Jak funguje živý katalog GitHubu

Při použití výchozího zdroje [GitHubIndex](src/Store.Core/GitHubIndex.cs) bez přihlášení prochází veřejné repozitáře účtu `Jirkas-prog`. Vynechá forky, archivy a profilový repozitář. V každém projektu hledá **jeden soubor `jirka-store.json` v kořeni výchozí větve**. Soubor může popisovat více aplikací. Repozitáře bez manifestu přeskočí. Samotné vydání balíčku položku do katalogu nepřidá.

Obchod kontroluje katalog při spuštění a pak přibližně každých 30 minut. Android kontroluje změny, dokud je obchod v popředí. Pro práci offline slouží poslední platná místní kopie a přibalený [výchozí katalog](catalog/desktop.json). Pro starší klienty zůstává [kompatibilní katalog](catalog/catalog.json). Při výpadku projektu nebo chybě manifestu může obchod zachovat jeho poslední platné položky. Pokud manifest chybí (HTTP 404), při úspěšné obnově položky projektu zmizí. Starší verze nepřepíše novější záznam. Vlastní zdroj se načítá přímo bez průzkumu GitHubu. Používejte jen důvěryhodné zdroje. Kontrolní součet potvrzuje shodu se souborem popsaným ve zvoleném katalogu.

### Jak přidat aplikaci

Jako vzor použijte [manifest obchodu](jirka-store.json), [WorkFlow Media](https://github.com/Jirkas-prog/workflow-media/blob/main/jirka-store.json), [doplňky pro Home Assistant](https://github.com/Jirkas-prog/home-assistant-addons/blob/main/jirka-store.json) nebo [Termux Zephyr](https://github.com/Jirkas-prog/termux-zephyr-android/blob/main/jirka-store.json). Do povinných polí `name` a `description` patří český název a popis. Anglické znění přidejte do `nameEn` a `descriptionEn` ve stejné položce. Obě jazykové verze sdílejí jedno ID, verzi a odkazy.

```json
{
  "schemaVersion": 1,
  "apps": [
    {
      "id": "freecad-fusion",
      "name": "FreeCAD Fusion",
      "nameEn": "FreeCAD Fusion",
      "category": "pc",
      "version": "0.21.0",
      "kind": "link",
      "description": "Přidejte do FreeCADu pás karet, strom modelu a časovou osu. Doplněk vyžaduje samostatnou instalaci FreeCADu.",
      "descriptionEn": "Add a ribbon, a model tree and a timeline to an existing FreeCAD installation.",
      "repository": "https://github.com/Jirkas-prog/freecad-fusion",
      "installUrl": "https://github.com/Jirkas-prog/freecad-fusion#readme",
      "iconUrl": "https://raw.githubusercontent.com/Jirkas-prog/freecad-fusion/main/store/freecad-fusion/icon.png",
      "screenshotUrl": "https://raw.githubusercontent.com/Jirkas-prog/freecad-fusion/main/store/freecad-fusion/preview.jpg"
    }
  ]
}
```

1. Použijte `schemaVersion` 1. Pole `apps` může obsahovat 1 až 200 položek, soubor nejvýše 512 KiB. Zvolte stabilní ID jedinečné napříč katalogem podle `^[a-z][a-z0-9-]{0,63}$`. Verze je číselná, například `1.2.3`. Pole `sourceRepo` doplní index automaticky.
2. Vyberte kategorii `pc`, `linux`, `macos`, `android`, `homeassistant`, `esp32`, `web` nebo `other`. Vydaná aplikace potřebuje popis, adresu vlastního repozitáře a přímé HTTPS odkazy na ikonu PNG a náhled JPEG z téhož repozitáře. Každý obrázek může mít nejvýše 3 MiB, 4096 px na stranu a 10 megapixelů. Mezipaměť rozlišuje obrázky podle URL a verze. Při výměně změňte jeden z těchto údajů. U položek `draft` mohou obrázky chybět. ESPHome Web má v repozitáři obchodu zvláštní výjimku jako externí projekt.
3. Pro `portable-zip`, `portable-exe` a `apk` nejprve zveřejněte balíček v GitHub Releases stejného projektu. Do `url` vložte přesnou adresu přílohy konkrétní verze a do `sha256` její kontrolní součet o 64 šestnáctkových znacích. Maximální velikost je 1 GiB. Přenosné aplikace Windows vyžadují relativní cestu `entryPoint` k EXE. APK potřebuje `packageName` a kladné, rostoucí `versionCode`. Ve společném repozitáři doplňků použijte `ha-addon` s adresou My Home Assistant v `installUrl`. Webový instalátor ESP32 má typ `esp-web`.
4. Strukturu kontroluje [CatalogIO](src/Store.Core/Catalog.cs). Původ položek a pravidla odkazů ověřuje `GitHubIndex.ReadManifest(repo, bytes)`. Vyzkoušejte stažení obrázků i balíčků bez přihlášení. [Testy indexu](tests/Store.Checks/IndexChecks.cs) používají místní testovací data.

Jedinou výjimku pro soubory APK mimo Releases má [Craft Hub a jeho editory](https://github.com/Jirkas-prog/artcraft_android/blob/main/jirka-store.json). Soubory používají adresy `https://raw.githubusercontent.com/Jirkas-prog/artcraft_android/main/apk/<název>-<versionCode>.apk`. Také u nich je povinný SHA-256.

V klonu pojmenovaném `jirka-store` zkontrolujte vlastní manifest i obrázky příkazem `dotnet run --project tools/Store.Index -c Release -- check .`. Místo tečky můžete uvést cestu k jinému klonu pojmenovanému přesně podle svého repozitáře.

## Sestavení a kontrola

Použijte .NET 8 SDK. Z kořene repozitáře spusťte testy jádra. Volitelný druhý příkaz prověří rozhraní Avalonia offline a uloží snímky do nové složky.

```sh
dotnet run --project tests/Store.Checks -c Release -- catalog/desktop.json catalog/catalog.json
dotnet run --project src/Store.Unix -c Release -- --verify-ui ./qa-desktop
```

Ve Windows spusťte v PowerShellu následující příkazy. Aplikace WinForms vznikne v `dist/windows-v2/`. Balicí nástroje připraví archivy a kontrolní součty. Balení pro Linux a macOS vyžaduje také Python 3.9+ a při prvním spuštění připojení k síti.

```powershell
./build.ps1 -WindowsRuntime 8.0.34
./tools/Package-Launchers.ps1
./tools/Package-Unix.ps1
./tools/Package-Unix.ps1 -VerifyOnly
```

Pro Android potřebujete rozšíření .NET 10 pro Android, Android SDK 36 a JDK 21. Ve Windows spusťte `./build.ps1 -Android`. Podpisový nástroj umí vytvořit nový vývojový klíč. Aktualizace již nainstalované aplikace vyžaduje původní podpisovou identitu. Podpisové soubory uchovávejte mimo Git.

[Licence ikon](src/Store.Windows/DockAssets/NOTICE.txt) · [Další projekty](https://github.com/Jirkas-prog/Jirkas-prog/blob/main/catalog.cs.md)
