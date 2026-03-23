using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace MacDisk.Core
{
    public class MountManager
    {
        private readonly Dictionary<string, Process> _activeMounts = new Dictionary<string, Process>(StringComparer.OrdinalIgnoreCase);
        public string LastMountError { get; private set; } = string.Empty;

        private static readonly char[] PreferredDriveLetters = "EFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();

        public MountManager()
        {
            Log("Engine initialized.");
        }

        public bool Mount(MacPartition partition, string password, string driveLetter)
        {
            LastMountError = string.Empty;

            driveLetter = MountSecurity.NormalizeDriveLetter(driveLetter);
            if (string.IsNullOrEmpty(driveLetter))
            {
                LastMountError = "Invalid drive letter.";
                return false;
            }

            if (_activeMounts.ContainsKey(driveLetter) || !IsDriveLetterAvailable(driveLetter))
            {
                LastMountError = $"Drive letter {driveLetter}: is already occupied.";
                return false;
            }

            string? executable = MountSecurity
                .GetMountHelperCandidates(partition.FilesystemType)
                .Select(MountSecurity.ResolveExecutablePath)
                .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

            if (string.IsNullOrEmpty(executable))
            {
                LastMountError = "Mount utility not found.";
                return false;
            }

            List<string> commandArgs = new List<string> { "-f", "1" };

            if (partition.FilesystemType == "HFS+" && partition.IsWritable)
            {
                commandArgs.Add("-w");
            }

            if (!string.IsNullOrEmpty(password))
            {
                commandArgs.Add("-p");
                commandArgs.Add(password);
            }

            commandArgs.Add(partition.DevicePath);
            commandArgs.Add($"{driveLetter}:");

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

                foreach (string argument in commandArgs)
                {
                    psi.ArgumentList.Add(argument);
                }

                Process? process = Process.Start(psi);
                if (process == null)
                {
                    LastMountError = "Could not start mount process.";
                    return false;
                }

                if (process.WaitForExit(3000))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    LastMountError = MountSecurity.SanitizeForLog(string.IsNullOrWhiteSpace(error) ? output : error);
                    return false;
                }

                _activeMounts[driveLetter] = process;
                return true;
            }
            catch (Exception ex)
            {
                LastMountError = MountSecurity.SanitizeForLog(ex.Message);
                return false;
            }
        }

        public bool MountAuto(MacPartition partition, string password, out string driveLetter, string? preferredDriveLetter = null)
        {
            LastMountError = string.Empty;
            string preferred = MountSecurity.NormalizeDriveLetter(preferredDriveLetter ?? string.Empty);
            if (!string.IsNullOrEmpty(preferred))
            {
                driveLetter = preferred;
                return Mount(partition, password, driveLetter);
            }

            driveLetter = GetFirstAvailableDriveLetter();
            if (string.IsNullOrEmpty(driveLetter))
            {
                LastMountError = "No available drive letters found (E:-Z:).";
                return false;
            }

            return Mount(partition, password, driveLetter);
        }

        public bool LooksLikePasswordRequiredFailure()
        {
            return MountSecurity.LooksLikePasswordRequiredFailure(LastMountError);
        }

        private bool IsDriveLetterAvailable(string driveLetter)
        {
            string normalized = MountSecurity.NormalizeDriveLetter(driveLetter);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            foreach (var drive in DriveInfo.GetDrives())
            {
                if (string.Equals(drive.Name.Substring(0, 1), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        private string GetFirstAvailableDriveLetter()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!string.IsNullOrEmpty(drive.Name))
                {
                    used.Add(drive.Name.Substring(0, 1));
                }
            }

            foreach (string active in _activeMounts.Keys)
            {
                used.Add(active);
            }

            foreach (char letter in PreferredDriveLetters)
            {
                string candidate = letter.ToString();
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private void Log(string message)
        {
            Debug.WriteLine(message);
            AppLogger.Log("MountManager", message);
        }
    }
}
