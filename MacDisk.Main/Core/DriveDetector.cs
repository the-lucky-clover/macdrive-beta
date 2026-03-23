using System;
using System.Collections.Generic;
using System.Management;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;

namespace MacDisk.Core
{
    /// <summary>
    /// Responsible for detecting USB drive arrival and scanning for Mac-formatted partitions.
    /// </summary>
    public class DriveDetector
    {
        private const string FsapfsMountPath = "fsapfsmount.exe";

        // P/Invoke for partition info
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const uint GENERIC_READ = 0x80000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint IOCTL_DISK_GET_PARTITION_INFO_EX = 0x00070048;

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
            [FieldOffset(0)]
            public int PartitionStyle;
            [FieldOffset(4)]
            public int PartitionNumber;
            [FieldOffset(8)]
            public long StartingOffset;
            [FieldOffset(16)]
            public long PartitionLength;
            [FieldOffset(24)]
            public int RewritePartition;
            [FieldOffset(32)]
            public PARTITION_INFORMATION_GPT Gpt;
        }

        private const int PARTITION_STYLE_GPT = 1;

        private static readonly Guid APFS_GUID = new Guid("7C3457EF-0000-11AA-AA11-00306543ECAC");
        private static readonly Guid HFS_GUID = new Guid("48465300-0000-11AA-AA11-00306543ECAC");
        private readonly Dictionary<string, bool> _encryptionProbeCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public event Action<List<MacPartition>>? DrivesUpdated;

        /// <summary>
        /// Starts monitoring for USB device arrival events using WMI.
        /// </summary>
        public void StartMonitoring()
        {
            Log("Starting WMI monitoring for USB drive arrival events.");
            try
            {
                ManagementEventWatcher watcher = new ManagementEventWatcher();
                WqlEventQuery query = new WqlEventQuery("SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_DiskDrive'");

                watcher.EventArrived += (s, e) =>
                {
                    Log("USB drive arrival event detected.");
                    // When a new drive is detected, perform a full scan
                    var partitions = ScanAllDrives();
                    DrivesUpdated?.Invoke(partitions);
                };

                watcher.Query = query;
                watcher.Start();
                Log("WMI monitoring started successfully.");
            }
            catch (Exception ex)
            {
                Log($"WMI Monitoring Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Scans all connected physical drives for APFS or HFS+ partitions.
        /// </summary>
        public List<MacPartition> ScanAllDrives()
        {
            Log("Starting scan for drives.");
            List<MacPartition> partitions = new List<MacPartition>();

            try
            {
                var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
                var drives = searcher.Get();
                Log($"Found {drives.Count} drives.");
                foreach (ManagementObject drive in drives)
                {
                    string deviceId = drive["DeviceID"]?.ToString() ?? "Unknown";
                    string model = drive["Model"]?.ToString() ?? "Generic Drive";
                    Log($"Processing drive: {deviceId}, Model: {model}");

                    // Query partitions for this drive
                    var partitionSearcher = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{deviceId}'}} WHERE AssocClass = Win32_DiskDriveToDiskPartition");
                    var parts = partitionSearcher.Get();
                    Log($"Found {parts.Count} partitions for drive {deviceId}.");
                    foreach (ManagementObject part in parts)
                    {
                        string partDeviceId = part["DeviceID"]?.ToString() ?? "";
                        Log($"Processing partition: {partDeviceId}");

                        // Check if it's a GPT Mac partition
                        string? fsType = IsMacPartition(partDeviceId);
                        if (fsType != null)
                        {
                            long size = Convert.ToInt64(part["Size"] ?? 0);
                            bool isEncrypted = IsEncrypted(partDeviceId, fsType);

                            var partition = new MacPartition
                            {
                                Name = $"{model} ({fsType} Partition)",
                                DevicePath = partDeviceId,
                                FilesystemType = fsType,
                                IsEncrypted = isEncrypted,
                                Size = size,
                                IsWritable = fsType == "HFS+" // HFS+ is writable, APFS may not be
                            };
                            partitions.Add(partition);
                            Log($"Added Mac partition: {partition.Name}, Type: {fsType}, Size: {size}");
                        }
                        else
                        {
                            Log($"Partition {partDeviceId} is not a Mac partition.");
                        }
                    }
                }
                Log($"Scan completed. Total Mac partitions found: {partitions.Count}");
            }
            catch (Exception ex)
            {
                Log($"Scan Error: {ex.Message}");
            }

            return partitions;
        }

        private string? IsMacPartition(string deviceId)
        {
            IntPtr handle = CreateFile(deviceId, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle == IntPtr.Zero)
            {
                Log($"Failed to open {deviceId}, error: {Marshal.GetLastWin32Error()}");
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
                    Log($"Partition {deviceId} type: {type}");
                    if (type == APFS_GUID)
                    {
                        fsType = "APFS";
                    }
                    else if (type == HFS_GUID)
                    {
                        fsType = "HFS+";
                    }
                }
                else
                {
                    Log($"Partition {deviceId} is not GPT.");
                }
            }
            else
            {
                Log($"DeviceIoControl failed for {deviceId}, error: {Marshal.GetLastWin32Error()}");
            }

            Marshal.FreeHGlobal(outBuffer);
            CloseHandle(handle);
            return fsType;
        }

        private bool IsEncrypted(string deviceId, string fsType)
        {
            if (!string.Equals(fsType, "APFS", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (_encryptionProbeCache.TryGetValue(deviceId, out bool cached))
            {
                return cached;
            }

            bool probeResult = ProbeApfsEncryptionWithHelper(deviceId);
            _encryptionProbeCache[deviceId] = probeResult;
            return probeResult;
        }

        private bool ProbeApfsEncryptionWithHelper(string deviceId)
        {
            string? executable = ResolveExecutablePath(FsapfsMountPath);
            if (string.IsNullOrEmpty(executable))
            {
                Log("Encryption probe skipped: fsapfsmount.exe not found. Falling back to encrypted=true for APFS.");
                return true;
            }

            string probeLetter = GetProbeDriveLetter();
            if (string.IsNullOrEmpty(probeLetter))
            {
                Log("Encryption probe skipped: no temporary probe drive letter available. Falling back to encrypted=true for APFS.");
                return true;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = executable,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };
                psi.ArgumentList.Add("-f");
                psi.ArgumentList.Add("1");
                psi.ArgumentList.Add(deviceId);
                psi.ArgumentList.Add($"{probeLetter}:");

                using Process? process = Process.Start(psi);
                if (process == null)
                {
                    Log("Encryption probe failed to launch process. Falling back to encrypted=true for APFS.");
                    return true;
                }

                if (process.WaitForExit(2500))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    string combined = MountSecurity.SanitizeForLog($"{output} {error}").ToLowerInvariant();

                    bool indicatesEncrypted = MountSecurity.LooksLikePasswordRequiredFailure(combined);

                    Log($"Encryption probe exited (code {process.ExitCode}). Result: {(indicatesEncrypted ? "encrypted" : "not encrypted")}");
                    return indicatesEncrypted;
                }

                process.Kill();
                process.WaitForExit(2000);
                Log("Encryption probe process stayed active without password; treating volume as not encrypted.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Encryption probe exception: {MountSecurity.SanitizeForLog(ex.Message)}. Falling back to encrypted=true for APFS.");
                return true;
            }
        }

        private static string GetProbeDriveLetter()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!string.IsNullOrEmpty(drive.Name))
                {
                    used.Add(drive.Name.Substring(0, 1));
                }
            }

            for (char letter = 'Z'; letter >= 'E'; letter--)
            {
                string candidate = letter.ToString();
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static string? ResolveExecutablePath(string executable)
        {
            if (string.IsNullOrWhiteSpace(executable))
            {
                return null;
            }

            if (Path.IsPathRooted(executable))
            {
                return File.Exists(executable) ? executable : null;
            }

            if (File.Exists(executable))
            {
                return Path.GetFullPath(executable);
            }

            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathEnv))
            {
                return null;
            }

            foreach (string folder in pathEnv.Split(Path.PathSeparator).Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                string candidate = Path.Combine(folder.Trim(), executable);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private void Log(string message)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string logEntry = $"[{timestamp}] [DriveDetector] {MountSecurity.SanitizeForLog(message)}";

            Debug.WriteLine(logEntry);
            AppLogger.Log("DriveDetector", message);
        }
    }

    public class MacPartition
    {
        public string Name { get; set; } = string.Empty;
        public string DevicePath { get; set; } = string.Empty;
        public string FilesystemType { get; set; } = "APFS"; // APFS or HFS+
        public bool IsEncrypted { get; set; }
        public bool IsWritable { get; set; }
        public long Size { get; set; }
        public string Status { get; set; } = "Ready";
        public string SizeDisplay => Size > 0
            ? $"{Size / (1024d * 1024d * 1024d):F2} GB"
            : "-";
    }
}
