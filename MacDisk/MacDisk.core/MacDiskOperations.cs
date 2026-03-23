using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using DokanNet;
using MacDisk.Core.Interfaces;

namespace MacDisk.Core.FileSystem
{
    /// <summary>
    /// Implements IDokanOperations to bridge Mac file system logic with Windows.
    /// </summary>
    public class MacDiskOperations : IDokanOperations
    {
        private readonly IMacFileSystem _macFs;

        public MacDiskOperations(IMacFileSystem macFs)
        {
            _macFs = macFs;
        }

        public NtStatus CreateFile(
            string fileName,
            DokanNet.FileAccess access,
            FileShare share,
            FileMode mode,
            FileOptions options,
            FileAttributes attributes,
            IDokanFileInfo info)
        {
            if (fileName == "\\") return DokanResult.Success;
            return DokanResult.Success;
        }

        public void Cleanup(string fileName, IDokanFileInfo info) { }

        public void CloseFile(string fileName, IDokanFileInfo info) { }

        public NtStatus ReadFile(string fileName, byte[] buffer, out int bytesRead, long offset, IDokanFileInfo info)
        {
            bytesRead = 0;
            return DokanResult.Success;
        }

        public NtStatus WriteFile(string fileName, byte[] buffer, out int bytesWritten, long offset, IDokanFileInfo info)
        {
            bytesWritten = 0;
            return DokanResult.AccessDenied;
        }

        public NtStatus FlushFileBuffers(string fileName, IDokanFileInfo info) => DokanResult.Success;

        public NtStatus GetFileInformation(string fileName, out FileInformation fileInfo, IDokanFileInfo info)
        {
            fileInfo = new FileInformation
            {
                FileName = fileName,
                Attributes = FileAttributes.Normal,
                CreationTime = DateTime.Now,
                LastAccessTime = DateTime.Now,
                LastWriteTime = DateTime.Now,
                Length = 0
            };
            return DokanResult.Success;
        }

        public NtStatus FindFiles(string fileName, out IList<FileInformation> files, IDokanFileInfo info)
        {
            files = new List<FileInformation>();
            return DokanResult.Success;
        }

        public NtStatus FindFilesWithPattern(string fileName, string searchPattern, out IList<FileInformation> files, IDokanFileInfo info)
        {
            files = new List<FileInformation>();
            return DokanResult.NotImplemented;
        }

        public NtStatus SetFileAttributes(string fileName, FileAttributes attributes, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus SetFileTime(string fileName, DateTime? creationTime, DateTime? lastAccessTime, DateTime? lastWriteTime, IDokanFileInfo info)
            => DokanResult.AccessDenied;

        public NtStatus DeleteFile(string fileName, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus DeleteDirectory(string fileName, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus MoveFile(string oldName, string newName, bool replace, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus SetEndOfFile(string fileName, long length, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus SetAllocationSize(string fileName, long length, IDokanFileInfo info) => DokanResult.AccessDenied;

        public NtStatus LockFile(string fileName, long offset, long length, IDokanFileInfo info) => DokanResult.Success;

        public NtStatus UnlockFile(string fileName, long offset, long length, IDokanFileInfo info) => DokanResult.Success;

        public NtStatus GetDiskFreeSpace(out long freeBytesAvailable, out long totalNumberOfBytes, out long totalNumberOfFreeBytes, IDokanFileInfo info)
        {
            freeBytesAvailable = _macFs.FreeSpace;
            totalNumberOfBytes = _macFs.TotalSize;
            totalNumberOfFreeBytes = _macFs.FreeSpace;
            return DokanResult.Success;
        }

        public NtStatus GetVolumeInformation(out string volumeLabel, out FileSystemFeatures features, out string fileSystemName, out uint maximumComponentLength, IDokanFileInfo info)
        {
            volumeLabel = _macFs.VolumeName;
            fileSystemName = _macFs.FileSystemType;
            features = FileSystemFeatures.ReadOnlyVolume | FileSystemFeatures.CaseSensitiveSearch;
            maximumComponentLength = 255;
            return DokanResult.Success;
        }

        public NtStatus GetFileSecurity(
            string fileName,
            out FileSystemSecurity security,
            AccessControlSections sections,
            IDokanFileInfo info)
        {
            security = null!;
            return DokanResult.NotImplemented;
        }

        public NtStatus SetFileSecurity(
            string fileName,
            FileSystemSecurity security,
            AccessControlSections sections,
            IDokanFileInfo info)
            => DokanResult.AccessDenied;

        public NtStatus Mounted(string mountPoint, IDokanFileInfo info) => DokanResult.Success;

        public NtStatus Unmounted(IDokanFileInfo info) => DokanResult.Success;

        public NtStatus FindStreams(string fileName, out IList<FileInformation> streams, IDokanFileInfo info)
        {
            streams = new List<FileInformation>();
            return DokanResult.NotImplemented;
        }
    }
}
