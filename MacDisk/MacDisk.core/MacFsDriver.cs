using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MacDisk.Core.Driver
{
    /// <summary>
    /// Defines the P/Invoke signatures and structures for interfacing with a 
    /// hypothetical external C/C++ driver DLL (MacFsDriver.dll) that handles 
    /// the low-level APFS/HFS+ file system operations.
    /// </summary>
    public static class MacFsDriver
    {
        private const string DllName = "MacFsDriver.dll";

        // --- Structures for Data Transfer ---

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MacFsFileInfo
        {
            public long FileSize;
            public long AllocationSize;
            public uint FileAttributes;
            public long CreationTime; // Unix timestamp or Windows FILETIME
            public long LastAccessTime;
            public long LastWriteTime;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string FileName;
        }

        // --- P/Invoke Function Signatures ---

        /// <summary>
        /// Initializes the driver and opens the physical disk handle.
        /// </summary>
        /// <param name="diskPath">Physical path to the disk (e.g., "\\.\PhysicalDrive1").</param>
        /// <param name="readOnly">True for read-only access.</param>
        /// <returns>A handle (IntPtr) to the opened volume, or IntPtr.Zero on failure.</returns>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr MacFs_OpenVolume(
            [MarshalAs(UnmanagedType.LPWStr)] string diskPath, 
            [MarshalAs(UnmanagedType.Bool)] bool readOnly);

        /// <summary>
        /// Closes the volume handle and cleans up resources.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MacFs_CloseVolume(IntPtr volumeHandle);

        /// <summary>
        /// Reads data from the volume.
        /// </summary>
        /// <param name="volumeHandle">Handle to the opened volume.</param>
        /// <param name="buffer">Buffer to receive the data.</param>
        /// <param name="offset">Offset within the file to start reading.</param>
        /// <param name="length">Number of bytes to read.</param>
        /// <param name="bytesRead">Actual number of bytes read.</param>
        /// <returns>0 on success, non-zero error code otherwise.</returns>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MacFs_ReadFile(
            IntPtr volumeHandle, 
            IntPtr fileHandle, // Assuming a separate file handle is managed by the driver
            [Out] byte[] buffer, 
            long offset, 
            int length, 
            out int bytesRead);

        /// <summary>
        /// Writes data to the volume.
        /// </summary>
        /// <returns>0 on success, non-zero error code otherwise.</returns>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MacFs_WriteFile(
            IntPtr volumeHandle, 
            IntPtr fileHandle, 
            [In] byte[] buffer, 
            long offset, 
            int length, 
            out int bytesWritten);

        /// <summary>
        /// Retrieves file metadata.
        /// </summary>
        /// <param name="path">Path to the file/directory.</param>
        /// <param name="info">Structure to be filled with file information.</param>
        /// <returns>0 on success, non-zero error code otherwise.</returns>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MacFs_GetFileInfo(
            IntPtr volumeHandle, 
            [MarshalAs(UnmanagedType.LPWStr)] string path, 
            out MacFsFileInfo info);

        /// <summary>
        /// Enumerates files in a directory.
        /// </summary>
        /// <param name="path">Path to the directory.</param>
        /// <param name="callback">A function pointer to receive file information.</param>
        /// <returns>0 on success, non-zero error code otherwise.</returns>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MacFs_FindFiles(
            IntPtr volumeHandle, 
            [MarshalAs(UnmanagedType.LPWStr)] string path, 
            IntPtr callback); // Using IntPtr for a function pointer/delegate
    }
}
