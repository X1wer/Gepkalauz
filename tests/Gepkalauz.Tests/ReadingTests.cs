// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using Gepkalauz.Core.Data;
using Gepkalauz.Core.Native;

namespace Gepkalauz.Tests;

public class ReadingTests
{
    [Theory]
    [InlineData("Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz", "Intel Core i7-8700K")]
    [InlineData("12th Gen Intel(R) Core(TM) i5-12400F", "Intel Core i5-12400F")]
    [InlineData("Intel(R) Pentium(R) Silver N5030 CPU @ 1.10GHz", "Intel Pentium Silver N5030")]
    [InlineData("Intel(R) Core(TM) Ultra 7 155H", "Intel Core Ultra 7 155H")]
    [InlineData("AMD Ryzen 5 5600X 6-Core Processor             ", "AMD Ryzen 5 5600X")]
    [InlineData("AMD Ryzen 7 7730U with Radeon Graphics", "AMD Ryzen 7 7730U")]
    [InlineData("AMD Athlon(tm) II X2 250 Processor", "AMD Athlon II X2 250")]
    [InlineData("Something New 9000", "Something New 9000")]
    public void ProcessorNames(string raw, string expected) => Assert.Equal(expected, Names.Processor(raw));

    [Theory]
    [InlineData("Micro-Star International Co., Ltd.", "MSI")]
    [InlineData("ASUSTeK COMPUTER INC.", "ASUS")]
    [InlineData("LENOVO", "Lenovo")]
    [InlineData("To Be Filled By O.E.M.", null)]
    [InlineData("Default string", null)]
    [InlineData("System manufacturer", null)]
    [InlineData("  ", null)]
    [InlineData("0000", null)]
    [InlineData("Alza", "Alza")]
    public void Makers(string raw, string? expected) => Assert.Equal(expected, Names.Maker(raw));

    [Theory]
    [InlineData("LGA1151", "LGA1151")]
    [InlineData("AM4", "AM4")]
    [InlineData("FP6", "FP6")]
    [InlineData("Socket 1700", "Socket 1700")]
    [InlineData("U3E1", null)]
    [InlineData("CPU 1", null)]
    public void Sockets(string raw, string? expected) => Assert.Equal(expected, Names.Socket(raw));

    [Fact]
    public void NumbersArriveInTheScriptingInterfacesTypes()
    {
        var row = new WmiRow(new Dictionary<string, object?> { ["a"] = -1048576, ["b"] = "2048408248320", ["c"] = (short)67, ["d"] = null, ["e"] = DBNull.Value, ["f"] = "x" });
        Assert.Equal(4293918720, row.Number("a"));
        Assert.Equal(2048408248320, row.Number("b"));
        Assert.Equal(67, row.Number("c"));
        Assert.Null(row.Number("d"));
        Assert.Null(row.Number("e"));
        Assert.Null(row.Number("f"));
        Assert.Null(row.Number("missing"));
    }

    [Fact]
    public void Dates()
    {
        var expected = new DateTimeOffset(2026, 12, 22, 10, 36, 48, TimeSpan.FromHours(1)).LocalDateTime;
        Assert.Equal(expected, WmiRow.ParseDate("20261222103648.500000+060"));
        Assert.Null(WmiRow.ParseDate("not a date"));
        Assert.Null(WmiRow.ParseDate(null));
        Assert.Equal(new DateTime(2026, 12, 9), SystemReader.ParseInstalledOn("12/9/2026"));
        Assert.Null(SystemReader.ParseInstalledOn(""));
    }

    [Theory]
    [InlineData(397568, true, true)] // Defender on, up to date
    [InlineData(393472, false, true)] // switched off
    [InlineData(397584, true, false)] // on, out of date
    [InlineData(266240, true, true)] // another maker's
    public void AntivirusState(long state, bool on, bool fresh) =>
        Assert.Equal(new AntivirusItem("X", on, fresh), SystemReader.ParseAntivirus("X", state));

    [Fact]
    public void VideoMemoryAboveFourGigabytesComesFromTheDriver()
    {
        var computer = new FakeComputer();
        Assert.Equal(17163091968, computer.ReadAll().Graphics!.Cards.Single().MemoryBytes);
        // Without the driver's number the 32-bit one is not believed at its limit...
        computer.Wmi["Win32_VideoController"][0]["PNPDeviceID"] = @"PCI\OTHER";
        Assert.Null(computer.ReadAll().Graphics!.Cards.Single().MemoryBytes);
        // ...but a smaller one is.
        computer.Wmi["Win32_VideoController"][0]["AdapterRAM"] = 1073741824;
        Assert.Equal(1073741824, computer.ReadAll().Graphics!.Cards.Single().MemoryBytes);
    }

    [Fact]
    public void MonitorDataIsMatched()
    {
        var m = new FakeComputer().ReadAll().Graphics!.Monitors.Single();
        Assert.Equal(("GV24", 2022), (m.Name, m.Year));
        Assert.Equal(23.8, m.Inches!.Value, 1);
        // Televisions report only their shape.
        Assert.Null(SystemReader.Inches(16, 9));
        Assert.Equal(@"DISPLAY\SAM0659\7&13ED442D&0&UID260", Displays.KeyFromPath(@"\\?\DISPLAY#SAM0659#7&13ed442d&0&UID260#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
    }

    [Fact]
    public void NvmeHealthLog()
    {
        var log = new byte[NvmeHealth.LogSize];
        Assert.Null(NvmeHealth.Parse(log));
        log[0] = 1;
        log[3] = 100;
        log[5] = 7;
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(48), 30114874);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(112), 900);
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(128), 3776);
        Assert.Equal(new DiskWear(7, 3776, 30114874L * 512_000, 900, 100, 1), NvmeHealth.Parse(log));
        BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(48), ulong.MaxValue);
        Assert.Equal(long.MaxValue, NvmeHealth.Parse(log)!.WrittenBytes);
        Assert.Null(NvmeHealth.Parse(log.AsSpan(0, 100)));
    }

    [Fact]
    public void CoresOfHybridProcessorsAreCounted()
    {
        static byte[] Core(byte efficiency)
        {
            var b = new byte[48];
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), b.Length);
            b[9] = efficiency;
            return b;
        }
        var counts = Machine.ParseCores([.. Core(1), .. Core(1), .. Core(0)]);
        Assert.Equal((2, 1), (counts[1], counts[0]));
        // A damaged answer must not loop for ever.
        Assert.Empty(Machine.ParseCores(new byte[48]));
    }

    [Fact]
    public void DisksAndPartitionsBelongTogether()
    {
        var disks = new FakeComputer().ReadAll().Storage!.Disks;
        Assert.Equal(["KINGSTON SKC3000D2048G", "ADATA HM800"], disks.Select(d => d.Name));
        Assert.Equal((DiskKind.Ssd, false, "GPT"), (disks[0].Kind, disks[0].IsExternal, disks[0].PartitionStyle));
        Assert.Equal([null, "C:"], disks[0].Partitions.Select(p => p.Letter));
        Assert.True(disks[1].IsExternal);
        Assert.Null(disks[1].Wear);
    }

    [Fact]
    public void OlderWindowsWithoutStorageClassesStillShowsTheDisks()
    {
        var computer = new FakeComputer();
        computer.Refused.UnionWith(["MSFT_PhysicalDisk", "MSFT_Partition", "MSFT_Disk"]);
        computer.Wmi["Win32_DiskDrive"] = [new() { ["Index"] = 0, ["Model"] = "WDC WD10", ["Size"] = "1000202273280", ["InterfaceType"] = "SCSI" }];
        var disk = computer.ReadAll().Storage!.Disks.Single();
        Assert.Equal(("WDC WD10", DiskHealth.Unknown), (disk.Name, disk.Health));
    }

    [Fact]
    public void ARefusedQuestionLeavesTheRestUntouched()
    {
        var computer = new FakeComputer();
        computer.Refused.Add("*");
        var reader = new SystemReader(computer, computer);
        var data = new SystemData();
        foreach (var loader in Loader.All)
        {
            loader.Read(reader)(data);
        }
        data.Heat = new HeatWatch(computer).Read(data.Storage!.Disks, FakeComputer.Now);
        Assert.NotEmpty(reader.Problems);
        Assert.NotNull(data.Windows);
        Assert.Empty(data.Processor!.Items);
        Assert.NotEmpty(data.Storage!.Volumes);
        // Nothing is left "loading" on the screen.
        var sections = new Core.Report.ReportBuilder(Core.Localization.Texts.For("hu"), data, FakeComputer.Now).Build();
        Assert.All(sections, s => Assert.True(!s.IsLoading && s.Headlines.Count > 0));
    }

    [Fact]
    public void NamesOfTasksAndServicesAreCleaned()
    {
        var data = new FakeComputer().ReadAll();
        Assert.Equal(["OneDrive Update", "Régi feladat"], data.Tasks!.Select(t => t.Name));
        Assert.Equal(["Vágólap", "Fax"], data.Services!.Select(s => s.Name));
    }

    /// <summary>The real Windows interfaces answer on the computer that runs the tests.</summary>
    [Fact]
    public void ThisComputerCanBeRead()
    {
        var machine = new Machine();
        Assert.True(machine.Memory()!.Usable > 0);
        Assert.Contains(machine.Volumes(), v => v.IsSystem && v.Bytes > 0);
        Assert.NotEmpty(machine.CoresByClass());
        Assert.All(machine.GraphicsTemperatures(), g => Assert.InRange(g.Celsius, 1, 150));
        var os = new Wmi().Query(@"root\cimv2", "Win32_OperatingSystem", ["Caption", "InstallDate"]).Single();
        Assert.Contains("Windows", os.Text("Caption"));
        Assert.NotNull(os.Date("InstallDate"));
    }
}
