using System;
using System.Threading;
using DokanNet;
using MacDisk.Core.FileSystem;
using MacDisk.Core.Interfaces;

namespace MacDisk.Core
{
    /// <summary>
    /// The main service class responsible for mounting and unmounting Mac volumes
    /// using the Dokan user-mode file system library.
    /// </summary>
    public class MacDisk
    {
        private readonly IMacFileSystem _macFs;
        private CancellationTokenSource _cancellationTokenSource;
        private Thread _mountThread;

        public MacDisk(IMacFileSystem macFs)
        {
            _macFs = macFs ?? throw new ArgumentNullException(nameof(macFs));
        }

        /// <summary>
        /// Mounts the Mac file system to the specified drive letter.
        /// </summary>
        /// <param name="driveLetter">The drive letter (e.g., "M:") to mount to.</param>
        public void Mount(string driveLetter)
        {
            if (_mountThread != null && _mountThread.IsAlive)
            {
                throw new InvalidOperationException("Volume is already mounted.");
            }

            var operations = new MacDiskOperations(_macFs);
            _cancellationTokenSource = new CancellationTokenSource();
            
            // Dokan mounting must be done on a separate thread as it is a blocking call
            _mountThread = new Thread(() =>
            {
                try
                {
                    // DokanOptions.Removable: Makes the drive appear as a removable disk.
                    // DokanOptions.NetworkDrive: Can be used for better performance/stability in some cases.
                    // DokanOptions.DebugMode: Useful for logging and debugging.
                    operations.Mount(driveLetter, DokanOptions.Removable, 500, _cancellationTokenSource.Token);
                }
                catch (DokanException ex)
                {
                    // Log the exception (e.g., drive letter already in use, Dokan driver not installed)
                    Console.WriteLine($"Dokan Mount Error: {ex.Message}");
                }
                finally
                {
                    // Clean up resources
                    _mountThread = null;
                    _cancellationTokenSource.Dispose();
                }
            });

            _mountThread.IsBackground = true;
            _mountThread.Start();
        }

        /// <summary>
        /// Unmounts the currently mounted volume.
        /// </summary>
        public void Unmount()
        {
            if (_mountThread == null || !_mountThread.IsAlive)
            {
                return;
            }

            // Request Dokan to unmount the volume
            Dokan.RemoveMountPoint(_macFs.VolumeName); // Assuming VolumeName is the mount point for simplicity
            
            // Signal the mounting thread to stop gracefully
            _cancellationTokenSource.Cancel();
            
            // Wait for the thread to finish
            _mountThread.Join(5000); // Wait up to 5 seconds
            
            if (_mountThread.IsAlive)
            {
                // Forcefully abort if it doesn't stop (should be avoided in production)
                // For a real application, Dokan.RemoveMountPoint should be sufficient.
                Console.WriteLine("Warning: Mount thread did not terminate gracefully.");
            }
        }
    }
}
