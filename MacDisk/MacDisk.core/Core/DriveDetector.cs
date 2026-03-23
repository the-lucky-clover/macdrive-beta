using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace MacDisk.Core
{
    public class DriveDetector
    {
        private const uint GENERIC_READ = 0x80000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint IOCTL_DISK_GET_PARTITION_INFO_EX = 0x00070048;
        private const int PARTITION_STYLE_GPT = 1;

        private static readonly Guid ApfsGuid = new Guid("7C3457EF-0000-11AA-AA11-00306543ECAC");
        private static readonly Guid HfsGuid = new Guid("48465300-0000-11AA-AA11-00306543ECAC");

        public event Action<List<MacPartition>>? DrivesUpdated;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        public struct PARTITION_INFORMATION_GPT
        {
            public Guid PartitionType;
            public Guid PartitionId;
            public ulong Attributes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 36)]
            public char[] Name;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct PARTITION_INFORMATION_EX
        {
            [FieldOffset(0)] public int PartitionStyle;
            [FieldOffset(4)] public int PartitionNumber;
            [FieldOffset(8)] public long StartingOffset;
            [FieldOffset(16)] public long PartitionLength;
            [FieldOffset(24)] public int RewritePartition;
            [FieldOffset(32)] public PARTITION_INFORMATION_Gpt Gpt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PARTITION_INFORMATION_Gpt
        {
            public Guid PartitionType;
            public Guid PartitionId;
            public ulong Attributes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 36)]
            public char[] Name;
        }

        public void StartMonitoring()
        {
            try
            {
                ManagementEventWatcher watcher = new ManagementEventWatcher();
                WqlEventQuery query = new WqlEventQuery("SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_DiskDrive'");
                watcher.EventArrived += (s, e) => DrivesUpdated?.Invoke(ScanAllDrives());
                watcher.Query = query;
                watcher.Start();
            }
            catch (Exception ex)
            {
                AppLogger.Log("DriveDetector", ex.Message);
            }
        }

        public List<MacPartition> ScanAllDrives()
        {
            List<MacPartition> partitions = new List<MacPartition>();

            try
            {
                var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
                var drives = searcher.Get();

                foreach (ManagementObject drive in drives)
                {
                    string deviceId = drive["DeviceID"]?.ToString() ?? "Unknown";
                    string model = drive["Model"]?.ToString() ?? "Generic Drive";

                    var partitionSearcher = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{deviceId}'}} WHERE AssocClass = Win32_DiskDriveToDiskPartition");
                    var parts = partitionSearcher.Get();
                    foreach (ManagementObject part in parts)
                    {
                        string partDeviceId = part["DeviceID"]?.ToString() ?? string.Empty;
                        string? fsType = IsMacPartition(partDeviceId);
                        if (fsType == null)
                        {
                            continue;
                        }

                        long size = Convert.ToInt64(part["Size"] ?? 0);
                        partitions.Add(new MacPartition
                        {
                            Name = $"{model} ({fsType} Partition)",
                            DevicePath = partDeviceId,
                            FilesystemType = fsType,
                            IsEncrypted = string.Equals(fsType, "APFS", StringComparison.OrdinalIgnoreCase),
                            Size = size,
                            IsWritable = fsType == "HFS+"
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            return partitions;
        }

        private string? IsMacPartition(string deviceId)
        {
            IntPtr handle = CreateFile(deviceId, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            IntPtr outBuffer = Marshal.AllocHGlobal(Marshal.SizeOf<PARTITION_INFORMATION_EX>());
            uint bytesReturned;
            bool success = DeviceIoControl(handle, IOCTL_DISK_GET_PARTITION_INFO_EX, IntPtr.Zero, 0, outBuffer, (uint)Marshal.SizeOf<PARTITION_INFORMATION_EX>(), out bytesReturned, IntPtr.Zero);

            string? fsType = null;
            if (success)
            {
                PARTITION_INFORMATION_EX info = Marshal.PtrToStructure<PARTITION_INFORMATION_EX>(outBuffer);
                if (info.PartitionStyle == PARTITION_STYLE_GPT)
                {
                    Guid type = info.Gpt.PartitionType;
                    if (type == ApfsGuid)
                    {
                        fsType = "APFS";
                    }
                    else if (type == HfsGuid)
                    {
                        fsType = "HFS+";
                    }
                }
            }

            Marshal.FreeHGlobal(outBuffer);
            CloseHandle(handle);
            return fsType;
        }
    }

    public class MacPartition
    {
        public string Name { get; set; } = string.Empty;
        public string DevicePath { get; set; } = string.Empty;
        public string FilesystemType { get; set; } = "APFS";
        public bool IsEncrypted { get; set; }
        public bool IsWritable { get; set; }
        public long Size { get; set; }
        public string Status { get; set; } = "Ready";
        public string SizeDisplay => Size > 0 ? $"{Size / (1024d * 1024d * 1024d):F2} GB" : "-";
    }
}
