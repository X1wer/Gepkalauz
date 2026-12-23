# PC Guide (Gépkalauz) – Windows

[Magyar változat](README.md)

Shows **what is inside the computer**: processor, memory, graphics card, monitor, disks and free space, mainboard,
sound, network, printer and Windows, in plain words and large letters. The essentials are in front, the rest opens with
a "Details" button. The size of the text and of the icons can be set: made for elderly people and people with low
vision too.

**It only reads**: it changes nothing in Windows, does not use the internet and never asks for administrator rights.

> **Download:** on the [releases page](https://github.com/X1wer/Gepkalauz/releases/latest)
> (`Gepkalauz-<version>-Windows-x64-portable.zip`, with its checksum in `SHA256SUMS`). After unpacking, `Gepkalauz.exe`
> starts without installation.

<p>
<img src="docs/screenshots/01-osszefoglalo.png" width="400" alt="Summary in large letters">
<img src="docs/screenshots/02-lemezek.png" width="400" alt="Disks and free space">
<img src="docs/screenshots/03-homerseklet.png" width="400" alt="Temperatures in detail">
</p>

## What does it show?

| Part | In front, in large letters | Opened |
|---|---|---|
| **Windows** | edition, version, virus protection, firewall | exact build, date of installation and last start, languages, power plan, .NET, protection; long lists: updates, services, scheduled tasks, important folders, environment variables |
| **Temperature and lifespan** | temperature of the graphics card and the disks, life left in the SSD and the battery | lowest and highest value, limits of warmth, an estimate in years, data written so far, data errors, number of charges |
| **Processor** | model, cores, threads, clock speed | caches, instruction sets, virtualization |
| **Memory** | size, type, how much is in use | for each module: size, speed, maker, part number, slot; free slots, the most that fits |
| **Graphics card and monitor** | model, own memory, resolution | driver, refresh rate, screen size, connection, year of manufacture |
| **Disks and free space** | size, type, free space with a bar, health | wear, hours of use (when the disk tells), connection, partitions, file system |
| **Computer and mainboard** | model of the computer or mainboard | BIOS version and date, Secure Boot, TPM, expansion slots |
| **Sound, network, devices** | sound card, connection, printer, devices with a fault | everything Windows knows as a device |
| **Battery** | charge, condition (portable computers only) | original and present capacity |

- **Copy**, **Save** as a text file and **Print**: choose whether only the essentials, the details too, or the long
  lists too should be included.
- **All details** opens every card at once. **Refresh** reads the data again. The temperatures are kept up to
  date by themselves while the window can be seen.
- Works with the keyboard: Tab between the buttons, Enter, Esc = back.

## Privacy

- The program **does not ask for or show serial numbers, the product key or the hardware (MAC) address of network
  cards.** The internal device identifiers of Windows may contain a serial number or a Bluetooth address; they are used
  only to sort the devices into groups and appear nowhere.
- What may be personal (the name of the computer and the user, IP addresses, the own names of Bluetooth devices,
  speakers, printers and drives, folders, environment variables) is **shown in the window only**; it is left out of
  copied, saved and printed text.
- No internet connection, no advertising, no tracking, no account.
- Saved text goes to **Downloads › Gépkalauz** or where you choose (Settings: "Always ask where to save"). The
  program's own settings are in `%LOCALAPPDATA%\Gepkalauz`.

## Good to know (limits)

- **It does not show the temperature of the processor**: that would need administrator rights and a separate driver. The
  temperature of the graphics card is shown when its driver tells it to Windows; that of the disks for NVMe SSDs and for
  other disks that tell it (USB disks mostly do not).
- "Warm" and "too hot" start at 70 and 80 °C for SSDs, at 50 and 60 °C for hard disks, and follow the card's own limit
  for graphics cards. It warns only while the program is open.
- The estimate of the lifespan is based on the use so far, with 8 hours a day. An SSD can fail for other reasons at any
  time.
- The data comes from Windows and the maker of the computer. What they do not tell is left out; a monitor or mainboard
  may give wrong or incomplete data about itself.
- "Good" disk health means that Windows reports no fault. It is no substitute for a backup.
- Wear, life left and hours of use can be read from NVMe SSDs only.
- A few names (such as the power plan and the time zone) are always in the language of Windows.

## Settings

Text size (70–250%), text thickness (normal, semi-bold, bold), icon size (small, medium, large, very large), colours
(same as Windows, light, dark), language (that of Windows, Hungarian, English), where files are saved.

## Requirements

Windows 10 (2004 or later) or Windows 11, 64-bit. Nothing to install: `Gepkalauz.exe` from the ZIP runs on its own
(.NET is included). The program is not digitally signed, so Windows SmartScreen may warn at the first start.

## Building

Needed: .NET SDK 10, Python 3, Windows. From the root of the repository:

```
dotnet test Gepkalauz.slnx                             # the tests
python -X utf8 -I tools/check_project.py               # texts, and that the program really only reads
dotnet run --project src/Gepkalauz.App -- --data-dir <test folder>
powershell -ExecutionPolicy Bypass -File tools/build-release.ps1   # dist/Gepkalauz-<version>-Windows-x64-portable.zip + SHA256SUMS
```

`--data-dir <folder>` is the test mode: settings and saved texts go to that folder, and copying writes to
`clipboard.txt` there instead of the clipboard.

**Window test**: with `GEPKALAUZ_NO_ACTIVATE=1`, `Gepkalauz.exe --data-dir <folder> --ui-test` starts behind the other
windows (it does not take the keyboard), reads this computer, goes through the interface, saves a picture of every step
under `<folder>\ui-test` and writes the result to `report.txt` (exit code 0 = all good). The pictures may show personal
names.

## Structure

- `src/Gepkalauz.Core` – the tested part that does not depend on the interface:
  - `Data/` – what is asked from Windows (WMI) and how it becomes data; `PrivacyGuard` looks at every query and refuses
    those asking for a serial number or key;
    `HeatWatch` reads the temperatures again and again;
  - `Native/` – what WMI does not tell: monitors, NVMe health, temperatures, battery, firewall, power plan, TPM;
  - `Report/` – plain cards from the data; `Sharing` is the only place that decides what may leave the window;
  - `Localization/`, `Settings/`, `Platform/` – texts (`Strings.hu.json`, `Strings.en.json`), settings, folders.
- `src/Gepkalauz.App` – the WPF interface, printing and the window test (`UiTest.cs`).
- `tests/Gepkalauz.Tests` – xunit tests with a made-up computer (`FakeComputer.cs`).

## Licence

GNU General Public License 3.0 or later (GPL-3.0-or-later), see [LICENSE](LICENSE). Licences of the components used:
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
