using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace MacDisk.Core
{
    /// <summary>
    /// MacDisk - CORE ENGINE
    /// Manages the lifecycle of the external mount processes with industrial-grade logging.
    /// </summary>
    public class MountManager
    {
        private readonly Dictionary<string, Process> _activeMounts = new Dictionary<string, Process>(StringComparer.OrdinalIgnoreCase);
        public string LastMountError { get; private set; } = string.Empty;

        private static readonly char[] PreferredDriveLetters = "EFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();

        public MountManager()
        {
            Log("Engine Initialized. Ready for high-performance mounting.");
        }

        public bool Mount(MacPartition partition, string password, string driveLetter)
        {
            LastMountError = string.Empty;
            Log($"Initiating mount sequence for: {partition.Name} (Type: {partition.FilesystemType})");

            driveLetter = MountSecurity.NormalizeDriveLetter(driveLetter);
            if (string.IsNullOrEmpty(driveLetter))
            {
                Log("ERROR: Invalid drive letter supplied for mount.");
                LastMountError = "Invalid drive letter.";
                return false;
            }

            if (_activeMounts.ContainsKey(driveLetter))
            {
                Log($"ERROR: Drive letter {driveLetter}: is already occupied by an active mount.");
                LastMountError = $"Drive letter {driveLetter}: is already occupied.";
                return false;
            }

            if (!IsDriveLetterAvailable(driveLetter))
            {
                Log($"ERROR: Drive letter {driveLetter}: is already in use by the system.");
                LastMountError = $"Drive letter {driveLetter}: is already in use by the system.";
                return false;
            }

            string? resolvedExecutable = MountSecurity
                .GetMountHelperCandidates(partition.FilesystemType)
                .Select(MountSecurity.ResolveExecutablePath)
                .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

            if (string.IsNullOrEmpty(resolvedExecutable))
            {
                string helpers = string.Join(", ", MountSecurity.GetMountHelperCandidates(partition.FilesystemType));
                Log($"CRITICAL ERROR: Mounting utility not found. Tried: {helpers}");
                LastMountError = $"Mount utility not found. Tried: {helpers}";
                return false;
            }

            List<string> commandArgs = new List<string> { "-f", "1" };

            if (partition.FilesystemType == "HFS+" && partition.IsWritable)
            {
                commandArgs.Add("-w");
                Log("Write access enabled for HFS+ volume.");
            }

            if (!string.IsNullOrEmpty(password))
            {
                commandArgs.Add("-p");
                commandArgs.Add(password);
                Log("Decryption credentials provided.");
            }

            commandArgs.Add(partition.DevicePath);
            commandArgs.Add($"{driveLetter}:");

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = resolvedExecutable,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };

                foreach (string argument in commandArgs)
                {
                    psi.ArgumentList.Add(argument);
                }

                Log($"Executing: {MountSecurity.BuildCommandPreview(resolvedExecutable, commandArgs, password)}");

                Process? process = Process.Start(psi);
                if (process != null)
                {
                    // Monitor for immediate failure (e.g., incorrect password)
                    if (process.WaitForExit(3000))
                    {
                        string output = process.StandardOutput.ReadToEnd();
                        string error = process.StandardError.ReadToEnd();
                        LastMountError = MountSecurity.SanitizeForLog(string.IsNullOrWhiteSpace(error) ? output : error);
                        Log($"MOUNT FAILED. Exit Code: {process.ExitCode}. Error: {MountSecurity.SanitizeForLog(error)}");
                        return false;
                    }

                    _activeMounts[driveLetter] = process;
                    Log($"SUCCESS: {partition.Name} mounted to {driveLetter}:");
                    return true;
                }
            }
            catch (Exception ex)
            {
                LastMountError = MountSecurity.SanitizeForLog(ex.Message);
                Log($"SYSTEM EXCEPTION during mount: {MountSecurity.SanitizeForLog(ex.Message)}");
            }

            return false;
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
                Log("ERROR: No available drive letters found for mounting.");
                LastMountError = "No available drive letters found (E:-Z:).";
                return false;
            }

            return Mount(partition, password, driveLetter);
        }

        public bool LooksLikePasswordRequiredFailure()
        {
            if (string.IsNullOrWhiteSpace(LastMountError))
            {
                return false;
            }

            return MountSecurity.LooksLikePasswordRequiredFailure(LastMountError);
        }

        public IReadOnlyCollection<string> GetActiveMountLetters()
        {
            return _activeMounts.Keys
                .Select(letter => string.IsNullOrWhiteSpace(letter) ? string.Empty : letter.ToUpperInvariant())
                .Where(letter => !string.IsNullOrWhiteSpace(letter))
                .OrderBy(letter => letter, StringComparer.Ordinal)
                .ToList();
        }

        public int UnmountAll()
        {
            string[] activeLetters = _activeMounts.Keys.ToArray();
            int unmounted = 0;

            foreach (string letter in activeLetters)
            {
                Unmount(letter);
                unmounted++;
            }

            return unmounted;
        }

        public void Unmount(string driveLetter)
        {
            string normalized = MountSecurity.NormalizeDriveLetter(driveLetter);
            if (_activeMounts.TryGetValue(normalized, out Process? process))
            {
                Log($"Initiating unmount sequence for drive {normalized}:");
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                        Log($"Process terminated for drive {normalized}:");
                    }
                }
                catch (Exception ex)
                {
                    Log($"ERROR during unmount of {normalized}: {MountSecurity.SanitizeForLog(ex.Message)}");
                }
                finally
                {
                    _activeMounts.Remove(normalized);
                    Log($"Drive {normalized}: released from active tracking.");
                }
            }
        }

        private void Log(string message)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string logEntry = $"[{timestamp}] {MountSecurity.SanitizeForLog(message)}";
            
            Debug.WriteLine(logEntry);
            AppLogger.Log("MountManager", message);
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
    }
}
