using System;
using System.Collections.Generic;
using System.IO;

namespace MacDisk.Core.Interfaces
{
    /// <summary>
    /// Represents a Mac-formatted file system (APFS or HFS+).
    /// </summary>
    public interface IMacFileSystem
    {
        string VolumeName { get; }
        long TotalSize { get; }
        long FreeSpace { get; }
        string FileSystemType { get; } // "APFS" or "HFS+"

        IEnumerable<MacFileInfo> GetDirectoryContents(string path);
        Stream OpenFile(string path, FileMode mode, FileAccess access);
        void Mount(string driveLetter);
        void Unmount();
    }

    public record MacFileInfo(string Name, long Size, DateTime CreationTime, DateTime ModificationTime, bool IsDirectory);
}
