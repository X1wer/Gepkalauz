# Gépkalauz – Windows

[English version](README.en.md)

Megmutatja, **mi van a számítógépben**: processzor, memória, videokártya, monitor, lemezek és szabad hely, alaplap,
hang, hálózat, nyomtató és a Windows, érthető szavakkal, nagy betűkkel. Elöl a lényeg látszik, a többi egy-egy
„Részletek” gombbal nyílik le. Állítható betű- és ikonméret: idősebbeknek, gyengébben látóknak is.

**Csak olvas**: a Windowson nem változtat semmit, nem használja az internetet, és nem kér rendszergazdai jogot.

> **Letöltés:** a [kiadások oldalán](https://github.com/X1wer/Gepkalauz/releases/latest)
> (`Gepkalauz-<verzió>-Windows-x64-portable.zip`, mellette az ellenőrző összeg a `SHA256SUMS` fájlban). Kibontás után
> a `Gepkalauz.exe` telepítés nélkül indul.

<p>
<img src="docs/screenshots/01-osszefoglalo.png" width="400" alt="Összefoglaló nagy betűkkel">
<img src="docs/screenshots/02-lemezek.png" width="400" alt="Lemezek és szabad hely">
<img src="docs/screenshots/03-homerseklet.png" width="400" alt="Hőmérsékletek részletesen">
</p>

## Mit mutat?

| Rész | Elöl, nagy betűkkel | Lenyitva |
|---|---|---|
| **Windows** | kiadás, változat, vírusvédelem, tűzfal | pontos verzió, telepítés és utolsó indítás ideje, nyelvek, energiaséma, .NET, védelem; hosszú listák: frissítések, szolgáltatások, ütemezett feladatok, fontos mappák, környezeti változók |
| **Hőmérséklet és élettartam** | a videokártya és a lemezek hőfoka, az SSD és az akkumulátor hátralévő élettartama | legalacsonyabb és legmagasabb érték, melegedési határok, becslés évekre, eddig ráírt adat, adathibák, töltések száma |
| **Processzor** | típus, magok, szálak, órajel | gyorsítótárak, utasításkészletek, virtualizáció |
| **Memória** | méret, fajta, mennyi van használatban | modulonként: méret, sebesség, gyártó, típusszám, hely; üres helyek, legfeljebb mennyi tehető bele |
| **Videokártya és monitor** | típus, saját memória, felbontás | meghajtóprogram, képfrissítés, képátló, csatlakozás, gyártási év |
| **Lemezek és szabad hely** | méret, fajta, szabad hely csíkkal, állapot | elhasználódás, bekapcsolási idő (ha a lemez elárulja), csatlakozás, részek, fájlrendszer |
| **Számítógép és alaplap** | gép vagy alaplap típusa | BIOS verziója és dátuma, biztonságos rendszerindítás, TPM, bővítőhelyek |
| **Hang, hálózat, eszközök** | hangkártya, kapcsolat, nyomtató, hibás eszközök | minden, amit a Windows eszközként ismer |
| **Akkumulátor** | töltöttség, állapot (csak hordozható gépen) | eredeti és mostani kapacitás |

- **Másolás**, **Mentés** szövegfájlba és **Nyomtatás**: választható, hogy csak a lényeg, a részletek is, vagy a hosszú
  listák is benne legyenek.
- **Minden részlet**: egy gombbal minden kártya lenyílik. **Frissítés**: újraolvassa az adatokat. A hőmérsékletek
  maguktól is frissülnek, amíg az ablak látszik.
- Billentyűzettel is kezelhető: Tab a gombok között, Enter, Esc = vissza.

## Adatvédelem

- **Sorozatszámot, termékkulcsot és a hálózati kártya gyári címét (MAC) a program nem kérdezi le és nem mutatja.** A
  Windows belső eszközazonosítóiban előfordulhat sorozatszám vagy Bluetooth-cím; ezeket csak az eszközök
  csoportosításához használja, sehol nem jelennek meg.
- Ami személyes lehet (a gép és a felhasználó neve, IP-címek, a Bluetooth-eszközök, hangszórók, nyomtatók és
  meghajtók saját neve, mappák, környezeti változók), az **csak az ablakban látszik**; a másolt, mentett és nyomtatott
  szövegbe nem kerül bele.
- Nincs benne internetkapcsolat, reklám, követés, fiók.
- A mentett szöveg a **Letöltések › Gépkalauz** mappába kerül, vagy oda, ahova választod (Beállítások: „Mindig
  kérdezze meg, hova mentsen”). A program saját beállításai: `%LOCALAPPDATA%\Gepkalauz`.

## Amit érdemes tudni (korlátok)

- **A processzor hőmérsékletét nem mutatja**: ahhoz rendszergazdai jog és külön illesztőprogram kellene. A
  videokártyáét akkor látja, ha a meghajtóprogramja megadja a Windowsnak; a lemezekét NVMe SSD-ről, és amelyik másik
  lemez elárulja (USB-s lemez többnyire nem).
- A „meleg” és a „túl meleg” határa SSD-nél 70 és 80 °C, merevlemeznél 50 és 60 °C, videokártyánál a kártya saját
  határához igazodik. Csak akkor figyelmeztet, amikor a program nyitva van.
- Az élettartambecslés az eddigi használatból számol, napi 8 órával. Az SSD más okból bármikor elromolhat.
- Az adatok a Windowstól és a gép gyártójától származnak. Amit azok nem árulnak el, az kimarad; előfordul, hogy egy
  monitor vagy alaplap hibás vagy hiányos adatot ad magáról.
- A „jó” lemezállapot azt jelenti, hogy a Windows nem jelez hibát. Nem helyettesíti a biztonsági mentést.
- Az elhasználódást, a hátralévő élettartamot és a bekapcsolási időt csak NVMe SSD-ről tudja kiolvasni.
- Néhány név (például az energiaséma és az időzóna) mindig a Windows nyelvén jelenik meg.

## Beállítások

Betűméret (70–250%), betűvastagság (normál, félkövér, vastag), ikonok mérete (kicsi, közepes, nagy, nagyon nagy),
színek (a Windows szerint, világos, sötét), nyelv (a Windowsé, magyar, angol), a mentés helye.

## Követelmények

Windows 10 (2004-es vagy újabb) vagy Windows 11, 64 bites. Telepíteni nem kell: a ZIP-ből kibontott `Gepkalauz.exe`
magában elindul (a .NET is benne van). A program nincs digitálisan aláírva, ezért az első indításkor a Windows
SmartScreen figyelmeztethet.

## Fordítás

Szükséges: .NET SDK 10, Python 3, Windows. A parancsok a repó gyökeréből:

```
dotnet test Gepkalauz.slnx                             # a tesztek
python -X utf8 -I tools/check_project.py               # szövegek, és hogy a program tényleg csak olvas
dotnet run --project src/Gepkalauz.App -- --data-dir <próbamappa>
powershell -ExecutionPolicy Bypass -File tools/build-release.ps1   # dist/Gepkalauz-<verzió>-Windows-x64-portable.zip + SHA256SUMS
```

A `--data-dir <mappa>` próbaüzem: a beállítások és a mentett szövegek abba a mappába kerülnek, a másolás pedig a
vágólap helyett a `clipboard.txt` fájlba ír.

**Ablakos próba**: `GEPKALAUZ_NO_ACTIVATE=1` mellett `Gepkalauz.exe --data-dir <mappa> --ui-test` – a program a többi
ablak mögött indul (nem veszi el a billentyűzetet), beolvassa ezt a gépet, végigmegy a felületen, képet ment minden
lépésről a `<mappa>\ui-test` alá, és a `report.txt`-be írja az eredményt (kilépési kód 0 = minden rendben). A képeken
személyes nevek is látszhatnak.

## Felépítés

- `src/Gepkalauz.Core` – a felülettől független, tesztelt rész:
  - `Data/` – mit kérdez a Windowstól (WMI), és hogyan lesz belőle adat; a `PrivacyGuard` minden lekérdezést megnéz, és
    a sorozatszámot vagy kulcsot kérőt elutasítja;
    a `HeatWatch` olvassa újra meg újra a hőmérsékleteket;
  - `Native/` – ami WMI-ből nem jön ki: monitorok, NVMe-állapot, hőmérsékletek, akkumulátor, tűzfal, energiaséma, TPM;
  - `Report/` – az adatokból érthető kártyák; a `Sharing` az egyetlen hely, ahol eldől, mi kerülhet ki az ablakból;
  - `Localization/`, `Settings/`, `Platform/` – szövegek (`Strings.hu.json`, `Strings.en.json`), beállítások, mappák.
- `src/Gepkalauz.App` – a WPF-felület, a nyomtatás és az ablakos próba (`UiTest.cs`).
- `tests/Gepkalauz.Tests` – xunit-tesztek egy kitalált számítógéppel (`FakeComputer.cs`).

## Licenc

GNU General Public License 3.0 vagy későbbi (GPL-3.0-or-later), lásd [LICENSE](LICENSE). A felhasznált összetevők
licencei: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
