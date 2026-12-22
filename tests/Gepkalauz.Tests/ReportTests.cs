// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Localization;
using Gepkalauz.Core.Report;

namespace Gepkalauz.Tests;

public class ReportTests
{
    private static readonly CultureInfo Hu = CultureInfo.GetCultureInfo("hu-HU");

    [Theory]
    [InlineData(656354709504, "611 GB")]
    [InlineData(2047249215488, "1,86 TB")]
    [InlineData(1195695407104, "1,08 TB")]
    [InlineData(15_500_000_000, "14,4 GB")]
    [InlineData(1073741824000, "0,97 TB")]
    [InlineData(0, "0 B")]
    [InlineData(209715200, "200 MB")]
    public void SpaceLikeInFileExplorer(long bytes, string expected) => Assert.Equal(expected, Units.Space(bytes, Hu));

    [Theory]
    [InlineData(2048408248320, "2 TB")]
    [InlineData(1000204886016, "1 TB")]
    [InlineData(500107862016, "500 GB")]
    [InlineData(256060514304, "256 GB")]
    [InlineData(1500301910016, "1,5 TB")]
    [InlineData(3840755982336, "3,84 TB")]
    public void DiskSizesLikeOnTheBox(long bytes, string expected) => Assert.Equal(expected, Units.DiskSize(bytes, Hu));

    [Theory]
    [InlineData(34359738368, "32 GB")]
    [InlineData(17163091968, "16 GB")]
    [InlineData(536870912, "512 MB")]
    [InlineData(1610612736, "1,5 GB")]
    public void MemorySizes(long bytes, string expected) => Assert.Equal(expected, Units.Memory(bytes, Hu));

    private static (string Main, string? Sub) Head(InfoSection s, int n = 0) => (s.Headlines[n].Main, s.Headlines[n].Sub);

    [Fact]
    public void MainLinesInHungarian()
    {
        var r = new FakeComputer().Report().ToDictionary(s => s.Kind);
        Assert.Equal(("Windows 11 Pro", "25H2 változat"), Head(r[SectionKind.Windows]));
        Assert.Equal(("Intel Core i7-8700K", "6 mag, 12 szál, 3,7 GHz"), Head(r[SectionKind.Processor]));
        Assert.Equal(("32 GB DDR4", "2 modul, 2400 MT/s"), Head(r[SectionKind.Memory]));
        Assert.Equal(("AMD Radeon RX 6900 XT", "16 GB saját memória"), Head(r[SectionKind.Graphics]));
        Assert.Equal(("Monitor: GV24", "1920 × 1080, 60 Hz"), Head(r[SectionKind.Graphics], 1));
        Assert.Equal(("MSI Z370-A PRO (MS-7B48)", "Asztali gép"), Head(r[SectionKind.Board]));
        Assert.Equal(("2 TB SSD", "KINGSTON SKC3000D2048G"), Head(r[SectionKind.Storage]));
        Assert.Equal(("6 TB külső lemez", "ADATA HM800"), Head(r[SectionKind.Storage], 1));
        Assert.Equal(["611 GB szabad (összesen 1,86 TB)", "1,08 TB szabad (összesen 5,45 TB)"], r[SectionKind.Storage].Bars.Select(b => b.Text));
        Assert.Equal("Realtek(R) Audio", r[SectionKind.Sound].Headlines[0].Main);
        Assert.Equal(("Wi-Fi: csatlakozva", "Realtek 8188GU Wireless LAN, 57,8 Mb/s"), Head(r[SectionKind.Network]));
        Assert.Equal("Nyomtató: Mária nyomtatója", r[SectionKind.Devices].Headlines.Single().Main);
        Assert.False(r.ContainsKey(SectionKind.Battery));
        Assert.All(r.Values.SelectMany(s => s.Statuses), s => Assert.Equal(StatusLevel.Good, s.Level));
    }

    [Fact]
    public void MainLinesInEnglish()
    {
        var c = new FakeComputer();
        Assert.Equal(("Intel Core i7-8700K", "6 cores, 12 threads, 3.7 GHz"), Head(c.Section(SectionKind.Processor, "en")));
        Assert.Equal("611 GB free (of 1.86 TB)", c.Section(SectionKind.Storage, "en").Bars[0].Text);
    }

    [Fact]
    public void NamesOfSpeakersStayInTheWindow()
    {
        var sound = new FakeComputer().Section(SectionKind.Sound);
        var speakers = sound.Groups.Single(g => g.Rows.Any(r => r.Value.Contains("Hangszóró (")));
        Assert.All(speakers.Rows, r => Assert.Null(r.Shared));
        Assert.Contains("csak itt látszik", speakers.Title);
    }

    [Fact]
    public void SlotsAreShownOnlyWhenTheMainboardTellsThemApart()
    {
        var c = new FakeComputer();
        Assert.Contains(c.Section(SectionKind.Board).Groups, g => g.Title == "Bővítőhelyek");
        c.Wmi["Win32_SystemSlot"][1]["CurrentUsage"] = 4;
        Assert.DoesNotContain(c.Section(SectionKind.Board).Groups, g => g.Title == "Bővítőhelyek");
    }

    [Theory]
    [InlineData("2.0", "Van, 2.0 változat")]
    [InlineData("", "Nem található vagy ki van kapcsolva")]
    [InlineData(null, null)]
    public void SecurityChip(string? version, string? expected)
    {
        var c = new FakeComputer { TpmVersion = version };
        Assert.Equal(expected, c.Section(SectionKind.Board).Groups.SelectMany(g => g.Rows).FirstOrDefault(r => r.Label.Contains("TPM"))?.Value);
    }

    [Fact]
    public void AReadyMadeComputerIsNamedByItsModel()
    {
        var c = new FakeComputer();
        c.Wmi["Win32_ComputerSystem"][0]["Manufacturer"] = "LENOVO";
        c.Wmi["Win32_ComputerSystem"][0]["Model"] = "IdeaPad 3 15IML05";
        c.Wmi["Win32_BaseBoard"][0]["Manufacturer"] = "LENOVO";
        c.Wmi["Win32_BaseBoard"][0]["Product"] = "LNVNB161216";
        c.Wmi["Win32_SystemEnclosure"][0]["ChassisTypes"] = new object[] { 10 };
        Assert.Equal(("Lenovo IdeaPad 3 15IML05", "Laptop, alaplap: Lenovo LNVNB161216"), Head(c.Section(SectionKind.Board)));
    }

    [Fact]
    public void TroubleIsPointedOut()
    {
        var c = new FakeComputer
        {
            FirewallNow = new(true, true, false),
            Drives = [new("C:", VolumeKind.Fixed, null, "NTFS", 255L << 30, 9L << 30, true), new("D:", VolumeKind.Fixed, null, "NTFS", 5000L << 30, 300L << 30, false)],
            Wear = new(3, 1, 1, 1, 100, 4),
        };
        c.Wmi["AntiVirusProduct"][0]["productState"] = 393472;
        c.Wmi["MSFT_PhysicalDisk"][0]["HealthStatus"] = (short)2;
        c.Wmi["Win32_PnPEntity"].Add(FakeComputer.Device("Mária telefonja", "Bluetooth", @"BTHENUM\DEV_1", 10));
        var r = c.Report().ToDictionary(s => s.Kind);
        Assert.Equal([StatusLevel.Warning, StatusLevel.Warning], r[SectionKind.Windows].Statuses.Select(s => s.Level));
        Assert.Equal([StatusLevel.Warning, StatusLevel.Bad, StatusLevel.Warning], r[SectionKind.Storage].Statuses.Select(s => s.Level));
        Assert.Equal([true, false], r[SectionKind.Storage].Bars.Select(b => b.IsLow));
        var problem = r[SectionKind.Devices].Statuses.Single();
        Assert.Contains("Mária telefonja", problem.Text);
        Assert.Null(problem.Shared);
    }

    [Fact]
    public void ALaptopShowsItsBattery()
    {
        var c = new FakeComputer { BatteryState = new(true, 87, false, null, null, 95) };
        c.Wmi["BatteryStaticData"] = [new() { ["DesignedCapacity"] = 50000 }];
        c.Wmi["BatteryFullChargedCapacity"] = [new() { ["FullChargedCapacity"] = 25000 }];
        var s = c.Section(SectionKind.Battery);
        Assert.Equal(("87% töltöttség", "akkumulátorról megy"), Head(s));
        Assert.Equal(StatusLevel.Warning, s.Statuses.Single().Level);
        Assert.Contains(s.Groups[0].Rows, r => r.Value == "1 óra 35 perc");
    }

    [Fact]
    public void HybridProcessors()
    {
        var c = new FakeComputer { Cores = new() { [0] = 4, [1] = 2 } };
        Assert.StartsWith("6 mag (2 gyors és 4 takarékos), 12 szál", c.Section(SectionKind.Processor).Headlines[0].Sub);
    }

    [Fact]
    public void PartsNotReadYetAreMarked()
    {
        var data = new SystemData();
        var builder = new ReportBuilder(Texts.For("hu"), data, FakeComputer.Now);
        Assert.All(builder.Build(), s => Assert.True(s.IsLoading));
        data.Failed.Add(SectionKind.Memory);
        Assert.False(builder.Section(SectionKind.Memory)!.IsLoading);
    }

    // ----- What leaves the window -----

    private static readonly string[] Personal = ["Mária", "Maria", "192.168.", "2001:db8", "10.5.0.2", "S-1-5"];

    [Theory]
    [InlineData("hu")]
    [InlineData("en")]
    public void NothingPersonalIsShared(string language)
    {
        var c = new FakeComputer();
        var sections = c.Report(language);
        // It is on the screen...
        var screen = string.Join("\n", sections.SelectMany(s => s.Headlines.Select(h => h.Main).Concat(s.Groups.SelectMany(g => g.Rows).Select(r => r.Value))));
        Assert.Contains("Mária telefonja", screen);
        Assert.Contains("192.168.77.23", screen);
        Assert.Contains("MARIA-GEPE", screen);
        // ...but not in any text that leaves it.
        foreach (var scope in Enum.GetValues<ShareScope>())
        {
            var text = Sharing.ToText(Sharing.Prepare(sections, scope), Texts.For(language), FakeComputer.Now);
            Assert.All(Personal, p => Assert.DoesNotContain(p, text, StringComparison.OrdinalIgnoreCase));
            Assert.Contains("Xerox Phaser 3020", text);
            Assert.Contains("Intel Core i7-8700K", text);
        }
    }

    [Fact]
    public void ScopesGrow()
    {
        var sections = new FakeComputer().Report();
        string Text(ShareScope s) => Sharing.ToText(Sharing.Prepare(sections, s), Texts.For("hu"), FakeComputer.Now);
        Assert.DoesNotContain("Utasításkészletek", Text(ShareScope.Summary));
        Assert.Contains("Utasításkészletek", Text(ShareScope.Details));
        Assert.DoesNotContain("Szolgáltatások", Text(ShareScope.Details));
        Assert.Contains("Szolgáltatások (2)", Text(ShareScope.Everything));
        Assert.StartsWith("Gépkalauz – a számítógép adatai, 2026. december 22. 20:45\r\n", Text(ShareScope.Summary));
    }

    [Fact]
    public void IdentifiersAreNeverAskedFor()
    {
        var c = new FakeComputer();
        c.BatteryState = c.BatteryState with { Present = true };
        c.ReadAll();
        Assert.True(c.Asked.Count > 60);
        Assert.DoesNotContain(c.Asked, a => PrivacyGuard.IsForbidden(a.Split('.')[1]));
        foreach (var bad in new[] { "SerialNumber", "IdentifyingNumber", "UUID", "ProcessorId", "OA3xOriginalProductKey", "VolumeSerialNumber", "SMBIOSAssetTag", "MACAddress", "PermanentAddress", "SerialNumberID" })
        {
            Assert.Throws<InvalidOperationException>(() => PrivacyGuard.Check(["Name", bad]));
            Assert.Throws<InvalidOperationException>(() => new Core.Native.Wmi().Query(@"root\cimv2", "Win32_BIOS", [bad]));
        }
        Assert.Throws<ArgumentException>(() => PrivacyGuard.Check([]));
    }

    [Fact]
    public void BothLanguagesHaveTheSameTexts()
    {
        Assert.Equal(Texts.For("en").Keys.Order(), Texts.For("hu").Keys.Order());
        // No text of the report is missing: a missing one would show its key ("Memory_Size").
        foreach (var language in Texts.Languages)
        {
            var c = new FakeComputer { BatteryState = new(true, 50, true, null, null, null) };
            var shown = c.Report(language).SelectMany(s => s.Groups.Select(g => g.Title).Append(s.Title).Concat(s.Headlines.Select(h => h.Main)).Concat(s.Groups.SelectMany(g => g.Rows).Select(r => r.Label)));
            Assert.DoesNotContain(shown, s => System.Text.RegularExpressions.Regex.IsMatch(s, "^[A-Z][a-z][A-Za-z]*_[A-Z]"));
        }
    }
}
