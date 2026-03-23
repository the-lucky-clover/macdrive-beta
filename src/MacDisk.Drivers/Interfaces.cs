using System;
using System.Collections.Generic;

namespace MacDisk.Drivers
{
    /// <summary>
    /// Interface for file system drivers
    /// </summary>
    public interface IFileSystemDriver
    {
        string FileSystemType { get; }
        bool IsValid { get; }

        bool Mount(string devicePath);
        void Unmount();

        IEnumerable<FileSystemEntry> ListDirectory(string path);
        byte[] ReadFile(string path, long offset, int length);
        bool WriteFile(string path, byte[] data, long offset);
    }

    /// <summary>
    /// File system entry information
    /// </summary>
    public class FileSystemEntry
    {
        public string Name { get; set; } = string.Empty;
        public bool IsDirectory { get; set; }
        public long Size { get; set; }
        public DateTime ModifiedTime { get; set; }
        public DateTime CreatedTime { get; set; }
        public string Permissions { get; set; } = string.Empty;
    }

    /// <summary>
    /// Physical disk interface
    /// </summary>
    public interface IPhysicalDisk
    {
        int Index { get; }
        long Size { get; }
        byte[] ReadBlock(long blockNumber);
        void WriteBlock(long blockNumber, byte[] data);
    }

    /// <summary>
    /// Volume interface for RAID support
    /// </summary>
    public interface IVolume
    {
        string VolumeType { get; }
        long Size { get; }
        byte[] ReadBlock(long blockNumber);
        void WriteBlock(long blockNumber, byte[] data);
    }
}