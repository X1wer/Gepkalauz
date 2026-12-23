// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Localization;
using Gepkalauz.Core.Native;
using Gepkalauz.Core.Report;

namespace Gepkalauz.Tests;

/// <summary>Temperatures and lifespan.</summary>
public class HeatTests
{
    private static readonly DiskItem Nvme = new() { Number = 0, Name = "KINGSTON", Kind = DiskKind.Ssd, Bus = "NVMe" };
    private static readonly DiskItem Hdd = new() { Number = 1, Name = "WDC", Kind = DiskKind.Hdd, Bus = "SATA" };

    private static InfoSection Card(FakeComputer c, string language = "hu") => c.Section(SectionKind.Health, language);

    private static string? Row(InfoSection s, string group, string label) => s.Groups.Single(g => g.Title == group).Rows.SingleOrDefault(r => r.Label == label)?.Value;

    [Fact]
    public void TheHealthLogTellsHeatAndErrors()
    {
        var log = new byte[NvmeHealth.LogSize];
        log[5] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(log.AsSpan(1), 324);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(160), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(log.AsSpan(192), 90);
        BinaryPrimitives.WriteUInt32LittleEndian(log.AsSpan(196), 5);
        var wear = NvmeHealth.Parse(log)!;
        Assert.Equal((51, 3L, 95L), (wear.Celsius, wear.MediaErrors, wear.HotMinutes));
        BinaryPrimitives.WriteUInt16LittleEndian(log.AsSpan(1), 0);
        Assert.Null(NvmeHealth.Parse(log)!.Celsius);
    }

    [Fact]
    public void TemperatureOfOtherDisks()
    {
        var answer = new byte[24 + 2 * 16];
        Assert.Null(DiskThermometer.Parse(answer));
        BinaryPrimitives.WriteUInt16LittleEndian(answer.AsSpan(12), 2);
        BinaryPrimitives.WriteInt16LittleEndian(answer.AsSpan(24 + 2), short.MinValue); // "not reported"
        BinaryPrimitives.WriteInt16LittleEndian(answer.AsSpan(40 + 2), 38);
        Assert.Equal(38, DiskThermometer.Parse(answer));
        // More sensors promised than sent.
        BinaryPrimitives.WriteUInt16LittleEndian(answer.AsSpan(12), 500);
        BinaryPrimitives.WriteInt16LittleEndian(answer.AsSpan(40 + 2), 0);
        Assert.Null(DiskThermometer.Parse(answer));
        Assert.Null(DiskThermometer.Parse(answer.AsSpan(0, 10)));
    }

    [Theory]
    [InlineData(340, 34)]
    [InlineData(346, 35)]
    [InlineData(0, null)]
    [InlineData(6553, null)]
    public void GraphicsTemperature(int tenths, int? celsius) => Assert.Equal(celsius, GraphicsThermometer.Celsius((uint)tenths));

    [Theory]
    [InlineData(100, 100)]
    [InlineData(1100, 110)]
    [InlineData(0, null)]
    [InlineData(300, null)]
    public void GraphicsLimit(int told, int? celsius) => Assert.Equal(celsius, GraphicsThermometer.Limit((uint)told));

    [Fact]
    public void LowestAndHighestAreRemembered()
    {
        var c = new FakeComputer();
        var watch = new HeatWatch(c);
        foreach (var celsius in new[] { 50, 60, 40 })
        {
            c.GraphicsHeat = [new("a", "GPU", celsius, null)];
            watch.Read([], FakeComputer.Now);
        }
        c.GraphicsHeat = [new("a", "GPU", 45, null), new("b", "GPU", 70, null)];
        var t = watch.Read([], FakeComputer.Now);
        Assert.Equal((45, 40, 60), (t[0].Celsius, t[0].Lowest, t[0].Highest));
        Assert.Equal((70, 70, 70), (t[1].Celsius, t[1].Lowest, t[1].Highest));
    }

    [Fact]
    public void HardDisksAreAskedOnceAMinute()
    {
        var c = new FakeComputer { GraphicsHeat = [] };
        c.DiskHeat[1] = 38;
        var watch = new HeatWatch(c);
        for (var s = 0; s < 60; s += 5)
        {
            Assert.Equal([51, 38], watch.Read([Nvme, Hdd], FakeComputer.Now.AddSeconds(s)).Select(t => t.Celsius));
        }
        Assert.Equal(1, c.DiskHeatAsked[1]);
        c.DiskHeat[1] = 41;
        Assert.Equal(41, watch.Read([Nvme, Hdd], FakeComputer.Now.AddSeconds(60))[1].Celsius);
        Assert.False(c.DiskHeatAsked.ContainsKey(0));
    }

    [Theory]
    [InlineData(69, 0, HeatLevel.Good)]
    [InlineData(70, 0, HeatLevel.Warm)]
    [InlineData(80, 0, HeatLevel.Hot)]
    [InlineData(60, DiskWear.TooHot, HeatLevel.Hot)]
    public void LevelsOfAnSsd(int celsius, int warning, HeatLevel level)
    {
        var c = new FakeComputer { GraphicsHeat = [], Wear = new(1, 1, 1, 1, 100, warning) { Celsius = celsius } };
        Assert.Equal(level, new HeatWatch(c).Read([Nvme], FakeComputer.Now).Single().Level);
    }

    [Theory]
    [InlineData(100, 89, HeatLevel.Good)]
    [InlineData(100, 90, HeatLevel.Warm)]
    [InlineData(100, 100, HeatLevel.Hot)]
    [InlineData(null, 84, HeatLevel.Good)]
    [InlineData(null, 95, HeatLevel.Hot)]
    [InlineData(83, 84, HeatLevel.Good)]
    public void LevelsOfAGraphicsCard(int? limit, int celsius, HeatLevel level)
    {
        var c = new FakeComputer { GraphicsHeat = [new("a", "GPU", celsius, limit)] };
        Assert.Equal(level, new HeatWatch(c).Read([], FakeComputer.Now).Single().Level);
    }

    [Fact]
    public void AThermometerThatFailsDoesNotStopTheOthers()
    {
        var c = new FakeComputer();
        c.Refused.Add("graphics");
        var watch = new HeatWatch(c);
        Assert.Equal(51, watch.Read([Nvme], FakeComputer.Now).Single().Celsius);
        Assert.Contains("EntryPointNotFoundException", watch.Problem);
        c.Refused.Clear();
        Assert.Equal(2, watch.Read([Nvme], FakeComputer.Now).Count);
        Assert.Null(watch.Problem);
    }

    [Fact]
    public void TheCard()
    {
        var s = Card(new FakeComputer());
        Assert.Equal(["Videokártya: 34 °C", "SSD: 51 °C"], s.Headlines.Select(h => h.Main));
        Assert.Equal(["AMD Radeon RX 6900 XT", "KINGSTON SKC3000D2048G"], s.Headlines.Select(h => h.Sub));
        Assert.Equal(["A mért hőmérsékletek rendben vannak", "Az SSD élettartama rendben van"], s.Statuses.Select(x => x.Text));
        var bar = Assert.Single(s.Bars);
        Assert.Equal(("SSD élettartama:", "99% van hátra", 0.99, false), (bar.Title, bar.Text, bar.Used, bar.IsLow));
        Assert.Equal("51 °C (rendben)", Row(s, "KINGSTON SKC3000D2048G – hőmérséklet", "Most"));
        Assert.Equal("Semennyit", Row(s, "KINGSTON SKC3000D2048G – hőmérséklet", "Ennyi időt töltött túlmelegedve egész életében"));
        Assert.Equal("100 °C", Row(s, "AMD Radeon RX 6900 XT – hőmérséklet", "Ettől számít túl melegnek"));
        Assert.Equal("több mint 20 év", Row(s, "KINGSTON SKC3000D2048G – élettartam", "Becslés, napi 8 óra használattal"));
        Assert.Equal("nem árulja el (állapota a Windows szerint: Jó)", Row(s, "Más lemezek élettartama", "ADATA HM800"));
        // Why the processor has none is told, too.
        Assert.Contains(s.Groups, g => g.Title == "Processzor – hőmérséklet");
        Assert.Equal("SSD: 51 °C", Card(new FakeComputer(), "en").Headlines[1].Main);
    }

    [Fact]
    public void TwoSsdsAreToldApart()
    {
        var c = new FakeComputer();
        c.Wmi["MSFT_PhysicalDisk"].Add(FakeComputer.Disk("2", "Samsung SSD 990", 4, 17, "1000204886016"));
        c.WearOfOthers = c.Wear;
        Assert.Equal(["SSD élettartama (KINGSTON SKC3000D2048G):", "SSD élettartama (Samsung SSD 990):"], Card(c).Bars.Select(b => b.Title));
    }

    [Fact]
    public void HeatAndWearArePointedOut()
    {
        var c = new FakeComputer { GraphicsHeat = [new("a", "GPU", 92, 100)], Wear = new(95, 9000, 1, 1, 100, DiskWear.TooHot) { Celsius = 85 } };
        var s = Card(c);
        Assert.Equal([StatusLevel.Bad, StatusLevel.Warning, StatusLevel.Warning], s.Statuses.Select(x => x.Level));
        Assert.StartsWith("Túl meleg: KINGSTON", s.Statuses[0].Text);
        Assert.StartsWith("Meleg: GPU", s.Statuses[1].Text);
        Assert.Contains("erősen elhasználódott (95%)", s.Statuses[2].Text);
        Assert.True(s.Bars.Single().IsLow);
        // Heat alone is no reason to tell on the card of the disks that this disk gives a warning.
        c.Wear = c.Wear with { UsedPercent = 1 };
        Assert.All(c.Section(SectionKind.Storage).Statuses, x => Assert.Equal(StatusLevel.Good, x.Level));
    }

    [Theory]
    [InlineData(0, 100, null)]
    [InlineData(1, 3776, 64.0)]
    [InlineData(50, 14610, 4.9)]
    [InlineData(100, 9000, 0.0)]
    [InlineData(130, 9000, 0.0)]
    public void YearsLeft(int used, long hours, double? years)
    {
        var wear = new DiskWear(used, hours, 1, 1, 100, 0);
        Assert.Equal(years, wear.YearsLeft is { } y ? Math.Round(y, 1) : null);
        Assert.InRange(wear.LeftPercent, 0, 100);
    }

    [Theory]
    [InlineData(0, 100, "még túl új a becsléshez")]
    [InlineData(50, 14610, "körülbelül 4 év")]
    [InlineData(97, 14610, "kevesebb mint 1 év")]
    [InlineData(104, 14610, "a tervezett élettartama letelt")]
    public void YearsLeftInWords(int used, long hours, string expected) =>
        Assert.Equal(expected, Row(Card(new FakeComputer { Wear = new(used, hours, 1, 1, 100, 0) }), "KINGSTON SKC3000D2048G – élettartam", "Becslés, napi 8 óra használattal"));

    [Fact]
    public void TheBatteryAgesToo()
    {
        var c = new FakeComputer { BatteryState = new(true, 87, true, null, null, null) };
        c.Wmi["BatteryStaticData"] = [new() { ["DesignedCapacity"] = 50000 }];
        c.Wmi["BatteryFullChargedCapacity"] = [new() { ["FullChargedCapacity"] = 25000 }];
        c.Wmi["BatteryCycleCount"] = [new() { ["CycleCount"] = 412 }];
        var s = Card(c);
        Assert.Equal(("Akkumulátor élettartama:", 0.5, true), (s.Bars[1].Title, s.Bars[1].Used, s.Bars[1].IsLow));
        Assert.Contains(s.Statuses, x => x.Level == StatusLevel.Warning && x.Text.Contains("50%"));
        Assert.Equal("412", Row(s, "Akkumulátor – élettartam", "Töltések száma eddig"));
        Assert.Contains(c.Section(SectionKind.Battery).Groups[0].Rows, r => r.Value == "412");
    }

    [Fact]
    public void AComputerThatTellsNothingSaysSo()
    {
        var c = new FakeComputer { GraphicsHeat = [], Wear = null };
        var s = Card(c);
        Assert.Equal("Ez a gép nem árul el hőmérsékletet", s.Headlines.Single().Main);
        Assert.Empty(s.Statuses);
        Assert.NotEmpty(s.Groups);
        // Not read yet is something else.
        Assert.True(new ReportBuilder(Texts.For("hu"), new SystemData(), FakeComputer.Now).Section(SectionKind.Health)!.IsLoading);
    }
}
