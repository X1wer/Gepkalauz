// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;

namespace Gepkalauz.Core.Native;

/// <summary>
/// The temperature that Windows itself asks from a disk (mostly SATA disks), without administrator rights. Many disks,
/// above all those behind a USB cable, give no answer.
/// </summary>
internal static class DiskThermometer
{
    private const int First = 24; // where the list of the sensors starts
    private const int Step = 16;

    public static int? Read(int diskNumber)
    {
        var request = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(request, 52); // StorageDeviceTemperatureProperty
        var answer = new byte[First + 8 * Step];
        return NvmeHealth.Ask(diskNumber, request, answer, First + Step) ? Parse(answer) : null;
    }

    /// <summary>The first sensor with a believable value (STORAGE_TEMPERATURE_DATA_DESCRIPTOR).</summary>
    internal static int? Parse(ReadOnlySpan<byte> answer)
    {
        if (answer.Length < First)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt16LittleEndian(answer[12..]);
        for (var i = 0; i < count && First + (i + 1) * Step <= answer.Length; i++)
        {
            var celsius = BinaryPrimitives.ReadInt16LittleEndian(answer[(First + i * Step + 2)..]);
            if (celsius is >= 1 and <= 150)
            {
                return celsius;
            }
        }
        return null;
    }
}
