// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Gepkalauz.Core.Data;
using Microsoft.Win32.SafeHandles;

namespace Gepkalauz.Core.Native;

/// <summary>
/// The health log of an NVMe disk. The disk is opened without read or write access (only questions about the device
/// itself are possible that way), which needs no administrator rights. Other disks simply give no answer.
/// </summary>
internal static class NvmeHealth
{
    private const uint QueryProperty = 0x2D1400; // IOCTL_STORAGE_QUERY_PROPERTY
    private const int Header = 8;
    private const int Protocol = 40;
    internal const int LogSize = 512;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, [Out] byte[] output, int outputSize, out int returned, IntPtr overlapped);

    public static DiskWear? Read(int diskNumber)
    {
        using var disk = CreateFileW($@"\\.\PhysicalDrive{diskNumber}", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (disk.IsInvalid)
        {
            return null;
        }
        var request = new byte[Header + Protocol + LogSize];
        void Put(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(offset), value);
        Put(0, 50); // StorageDeviceProtocolSpecificProperty
        Put(4, 0); // PropertyStandardQuery
        Put(8, 3); // ProtocolTypeNvme
        Put(12, 2); // NVMeDataTypeLogPage
        Put(16, 2); // SMART / health information
        Put(24, Protocol); // where the log starts
        Put(28, LogSize);
        var answer = new byte[request.Length];
        if (!DeviceIoControl(disk, QueryProperty, request, request.Length, answer, answer.Length, out var returned, IntPtr.Zero) || returned < answer.Length)
        {
            return null;
        }
        return Parse(answer.AsSpan(Header + Protocol));
    }

    /// <summary>The fields used here, at their places in the NVMe specification's log page 02h.</summary>
    internal static DiskWear? Parse(ReadOnlySpan<byte> log)
    {
        if (log.Length < LogSize || log.IndexOfAnyExcept((byte)0) < 0)
        {
            return null;
        }
        static long Count(ReadOnlySpan<byte> field)
        {
            // 128-bit counters; the lower half is enough for any real disk.
            var low = BinaryPrimitives.ReadUInt64LittleEndian(field);
            return low > long.MaxValue ? long.MaxValue : (long)low;
        }
        var units = Count(log[48..]);
        var written = units > long.MaxValue / 512_000 ? long.MaxValue : units * 512_000;
        return new DiskWear(log[5], Count(log[128..]), written, Count(log[112..]), log[3], log[0]);
    }
}
