using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MacDisk.Core.Interfaces;

namespace MacDisk.Core.Services
{
    /// <summary>
    /// Manages the lifecycle of all Mac volumes and integrates core services.
    /// This class acts as the main interface between the GUI and the core file system logic.
    /// </summary>
    public class MacDiskService
    {
        private readonly DiskService _diskDiscoveryService;
        private readonly PerformanceService _performanceService;
        private readonly ConcurrentDictionary<string, MacDiskMount> _mountedVolumes;

        public MacDiskService(DiskService diskDiscoveryService, PerformanceService performanceService)
        {
            _diskDiscoveryService = diskDiscoveryService ?? throw new ArgumentNullException(nameof(diskDiscoveryService));
            _performanceService = performanceService ?? throw new ArgumentNullException(nameof(performanceService));
            _mountedVolumes = new ConcurrentDictionary<string, MacDiskMount>();
        }

        /// <summary>
        /// Scans the system for all connectable Mac volumes.
        /// </summary>
        public IEnumerable<IMacFileSystem> GetAvailableVolumes()
        {
            return _diskDiscoveryService.ScanForMacDisks();
        }

        /// <summary>
        /// Mounts a specific Mac volume to a drive letter.
        /// </summary>
        /// <param name="volume">The volume to mount.</param>
        /// <param name="driveLetter">The drive letter (e.g., "M:")</param>
        /// <returns>True if mounting was successful, false otherwise.</returns>
        public bool MountVolume(IMacFileSystem volume, string driveLetter)
        {
            if (_mountedVolumes.ContainsKey(volume.VolumeName))
            {
                // Volume already mounted
                return false;
            }

            try
            {
                var mount = new MacDiskMount(volume);
                mount.Mount(driveLetter);
                
                if (_mountedVolumes.TryAdd(volume.VolumeName, mount))
                {
                    // Start performance monitoring for the newly mounted volume
                    _performanceService.StartMonitoring(volume.VolumeName, driveLetter);
                    return true;
                }
                
                // Should not happen, but unmount if add fails
                mount.Unmount();
                return false;
            }
            catch (Exception ex)
            {
                // Log exception
                Console.WriteLine($"Mounting failed for {volume.VolumeName}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Unmounts a volume by its name.
        /// </summary>
        public bool UnmountVolume(string volumeName)
        {
            if (_mountedVolumes.TryRemove(volumeName, out var mount))
            {
                mount.Unmount();
                _performanceService.StopMonitoring(volumeName);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Gets the latest performance metrics for a mounted volume.
        /// </summary>
        public PerformanceMetrics GetPerformanceMetrics(string volumeName)
        {
            return _performanceService.GetMetrics(volumeName);
        }
    }

    // Assuming MacDiskMount is the renamed MacDisk.cs from the previous step
    public class MacDiskMount
    {
        private readonly IMacFileSystem _macFs;
        // ... (rest of the mounting logic from MacDisk.cs)
        public MacDiskMount(IMacFileSystem macFs) { _macFs = macFs; }
        public void Mount(string driveLetter) { /* Actual Dokan mount logic */ }
        public void Unmount() { /* Actual Dokan unmount logic */ }
    }
}
