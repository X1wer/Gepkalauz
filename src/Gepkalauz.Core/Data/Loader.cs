// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
namespace Gepkalauz.Core.Data;

/// <summary>One part of the data that is read on its own, and the section it belongs to.</summary>
public sealed record Loader(string Name, SectionKind Section, Func<SystemReader, Action<SystemData>> Read)
{
    /// <summary>The part a section cannot be shown without. The long lists of Windows are extras, read after the rest.</summary>
    public bool IsMain => Name is not ("updates" or "services" or "tasks");

    private static Loader Part<T>(string name, SectionKind section, Func<SystemReader, T> read, Action<SystemData, T> store) =>
        new(name, section, reader =>
        {
            var part = read(reader);
            return data => store(data, part);
        });

    /// <summary>All parts; the main ones first.</summary>
    public static readonly IReadOnlyList<Loader> All =
    [
        Part("windows", SectionKind.Windows, r => r.ReadWindows(), (d, p) => d.Windows = p),
        Part("processor", SectionKind.Processor, r => r.ReadProcessor(), (d, p) => d.Processor = p),
        Part("memory", SectionKind.Memory, r => r.ReadMemory(), (d, p) => d.Memory = p),
        Part("graphics", SectionKind.Graphics, r => r.ReadGraphics(), (d, p) => d.Graphics = p),
        Part("board", SectionKind.Board, r => r.ReadBoard(), (d, p) => d.Board = p),
        Part("storage", SectionKind.Storage, r => r.ReadStorage(), (d, p) => d.Storage = p),
        Part("sound", SectionKind.Sound, r => r.ReadSound(), (d, p) => d.Sound = p),
        Part("network", SectionKind.Network, r => r.ReadNetwork(), (d, p) => d.Network = p),
        Part("devices", SectionKind.Devices, r => r.ReadDevices(), (d, p) => d.Devices = p),
        Part("battery", SectionKind.Battery, r => r.ReadBattery(), (d, p) => d.Battery = p),
        Part("updates", SectionKind.Windows, r => r.ReadUpdates(), (d, p) => d.Updates = p),
        Part("services", SectionKind.Windows, r => r.ReadServices(), (d, p) => d.Services = p),
        Part("tasks", SectionKind.Windows, r => r.ReadTasks(), (d, p) => d.Tasks = p),
    ];
}
