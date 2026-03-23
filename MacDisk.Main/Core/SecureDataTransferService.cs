using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace MacDisk.Core
{
    public enum TransferDirection
    {
        Unknown,
        MacToWindows,
        WindowsToMac,
        WindowsToWindows,
        MacToMac
    }

    public sealed class SecureTransferOptions
    {
        public bool Overwrite { get; set; }
        public bool VerifyIntegrity { get; set; } = true;
        public bool PreserveTimestamps { get; set; } = true;
        public bool BlockReparsePoints { get; set; } = true;
        public bool BlockDevicePaths { get; set; } = true;
        public bool BlockAlternateDataStreams { get; set; } = true;
        public bool NormalizeWindowsNames { get; set; } = true;
    }

    public sealed class SecureTransferResult
    {
        public int FilesTransferred { get; set; }
        public long BytesTransferred { get; set; }
        public string SourceHashHex { get; set; } = string.Empty;
        public string DestinationHashHex { get; set; } = string.Empty;
        public TransferDirection Direction { get; set; } = TransferDirection.Unknown;
    }

    public class SecureDataTransferService
    {
        private const int BufferSize = 1024 * 128;

        public SecureTransferResult TransferFile(string sourcePath, string destinationPath, TransferDirection direction, SecureTransferOptions? options = null)
        {
            options ??= new SecureTransferOptions();

            string sourceFullPath = ValidateAbsolutePath(sourcePath, nameof(sourcePath));
            string destinationFullPath = ValidateAbsolutePath(destinationPath, nameof(destinationPath));

            ValidateTransferPathPolicy(sourceFullPath, isDestination: false, options);
            ValidateTransferPathPolicy(destinationFullPath, isDestination: true, options);

            if (string.Equals(sourceFullPath, destinationFullPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Source and destination paths must be different.");
            }

            FileInfo sourceFile = new FileInfo(sourceFullPath);
            if (!sourceFile.Exists)
            {
                throw new FileNotFoundException("Source file was not found.", sourceFullPath);
            }

            if (options.BlockReparsePoints && IsReparsePoint(sourceFile))
            {
                throw new InvalidOperationException("Source file is a reparse point and blocked by policy.");
            }

            string destinationDirectoryPath = Path.GetDirectoryName(destinationFullPath)
                ?? throw new InvalidOperationException("Destination directory could not be determined.");
            DirectoryInfo destinationDirectory = new DirectoryInfo(destinationDirectoryPath);
            if (!destinationDirectory.Exists)
            {
                destinationDirectory.Create();
            }

            if (options.BlockReparsePoints && IsReparsePoint(destinationDirectory))
            {
                throw new InvalidOperationException("Destination directory is a reparse point and blocked by policy.");
            }

            if (File.Exists(destinationFullPath) && !options.Overwrite)
            {
                throw new IOException("Destination file already exists and overwrite is disabled.");
            }

            string tempPath = Path.Combine(destinationDirectory.FullName, $".macdisc_transfer_{Guid.NewGuid():N}.tmp");

            long totalBytes = CopyFileToTemp(sourceFile.FullName, tempPath, options);

            string sourceHash = string.Empty;
            string destinationHash = string.Empty;

            if (options.VerifyIntegrity)
            {
                sourceHash = ComputeFileHashHex(sourceFile.FullName);
                destinationHash = ComputeFileHashHex(tempPath);
                if (!string.Equals(sourceHash, destinationHash, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(tempPath);
                    throw new InvalidOperationException("Integrity verification failed: source and destination hashes differ.");
                }
            }

            if (options.Overwrite && File.Exists(destinationFullPath))
            {
                File.Replace(tempPath, destinationFullPath, null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, destinationFullPath);
            }

            if (options.PreserveTimestamps)
            {
                File.SetCreationTimeUtc(destinationFullPath, sourceFile.CreationTimeUtc);
                File.SetLastWriteTimeUtc(destinationFullPath, sourceFile.LastWriteTimeUtc);
                File.SetLastAccessTimeUtc(destinationFullPath, sourceFile.LastAccessTimeUtc);
            }

            return new SecureTransferResult
            {
                FilesTransferred = 1,
                BytesTransferred = totalBytes,
                SourceHashHex = sourceHash,
                DestinationHashHex = destinationHash,
                Direction = direction
            };
        }

        public SecureTransferResult TransferDirectory(string sourceDirectoryPath, string destinationDirectoryPath, TransferDirection direction, SecureTransferOptions? options = null)
        {
            options ??= new SecureTransferOptions();

            string sourceRoot = ValidateAbsolutePath(sourceDirectoryPath, nameof(sourceDirectoryPath));
            string destinationRoot = ValidateAbsolutePath(destinationDirectoryPath, nameof(destinationDirectoryPath));

            ValidateTransferPathPolicy(sourceRoot, isDestination: false, options);
            ValidateTransferPathPolicy(destinationRoot, isDestination: true, options);

            if (string.Equals(sourceRoot, destinationRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Source and destination directories must be different.");
            }

            DirectoryInfo sourceDirectory = new DirectoryInfo(sourceRoot);
            if (!sourceDirectory.Exists)
            {
                throw new DirectoryNotFoundException("Source directory does not exist.");
            }

            EnsureRootsNotNested(sourceRoot, destinationRoot);

            if (options.BlockReparsePoints && IsReparsePoint(sourceDirectory))
            {
                throw new InvalidOperationException("Source directory is a reparse point and blocked by policy.");
            }

            Directory.CreateDirectory(destinationRoot);

            if (options.BlockReparsePoints)
            {
                DirectoryInfo destinationDirectory = new DirectoryInfo(destinationRoot);
                if (IsReparsePoint(destinationDirectory))
                {
                    throw new InvalidOperationException("Destination directory is a reparse point and blocked by policy.");
                }
            }

            int filesTransferred = 0;
            long totalBytes = 0;

            foreach (string sourceFilePath in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(sourceRoot, sourceFilePath);
                string mappedRelative = MapRelativePathForDestination(relative, direction, options);
                string destinationFilePath = Path.Combine(destinationRoot, mappedRelative);
                EnsurePathUnderRoot(destinationRoot, destinationFilePath);

                SecureTransferResult fileResult = TransferFile(sourceFilePath, destinationFilePath, direction, options);
                filesTransferred += fileResult.FilesTransferred;
                totalBytes += fileResult.BytesTransferred;
            }

            return new SecureTransferResult
            {
                FilesTransferred = filesTransferred,
                BytesTransferred = totalBytes,
                Direction = direction
            };
        }

        private static void EnsureRootsNotNested(string sourceRoot, string destinationRoot)
        {
            string source = Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;
            string destination = Path.GetFullPath(destinationRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                 + Path.DirectorySeparatorChar;

            if (destination.StartsWith(source, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Destination directory must not be inside the source directory.");
            }

            if (source.StartsWith(destination, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Source directory must not be inside the destination directory.");
            }
        }

        private static string MapRelativePathForDestination(string relativePath, TransferDirection direction, SecureTransferOptions options)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return relativePath;
            }

            bool destinationIsWindows = direction == TransferDirection.MacToWindows || direction == TransferDirection.WindowsToWindows;
            if (!destinationIsWindows || !options.NormalizeWindowsNames)
            {
                return relativePath;
            }

            char[] separators = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
            string[] parts = relativePath.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return relativePath;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = WindowsNameSanitizer.SanitizeSegment(parts[i]);
            }

            return Path.Combine(parts);
        }

        private static void ValidateTransferPathPolicy(string fullPath, bool isDestination, SecureTransferOptions options)
        {
            if (options.BlockDevicePaths && LooksLikeDevicePath(fullPath))
            {
                throw new InvalidOperationException("Device paths are blocked by policy.");
            }

            if (options.BlockAlternateDataStreams && ContainsAlternateDataStream(fullPath))
            {
                throw new InvalidOperationException("Alternate data streams are blocked by policy.");
            }
        }

        private static bool LooksLikeDevicePath(string fullPath)
        {
            // Block raw device paths like \\.\PhysicalDrive0.
            return fullPath.StartsWith("\\\\.\\", StringComparison.OrdinalIgnoreCase)
                   || fullPath.StartsWith("\\\\?\\GLOBALROOT", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsAlternateDataStream(string fullPath)
        {
            // ADS syntax uses ':' after the root (C:\...) portion.
            string root = Path.GetPathRoot(fullPath) ?? string.Empty;
            string remainder = fullPath.Substring(root.Length);
            return remainder.Contains(':');
        }

        private static long CopyFileToTemp(string sourcePath, string tempPath, SecureTransferOptions options)
        {
            FileOptions outputFileOptions = FileOptions.SequentialScan;
            using FileStream sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
            using FileStream destinationStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, outputFileOptions);

            sourceStream.CopyTo(destinationStream, BufferSize);
            destinationStream.Flush(true);

            return sourceStream.Length;
        }

        private static bool IsReparsePoint(FileSystemInfo fileSystemInfo)
        {
            return (fileSystemInfo.Attributes & FileAttributes.ReparsePoint) != 0;
        }

        private static string ValidateAbsolutePath(string path, string argumentName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Path is required.", argumentName);
            }

            string fullPath = Path.GetFullPath(path);
            if (!Path.IsPathRooted(fullPath))
            {
                throw new ArgumentException("Path must be absolute.", argumentName);
            }

            return fullPath;
        }

        private static void EnsurePathUnderRoot(string rootPath, string candidatePath)
        {
            string root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(candidatePath);

            if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Destination path escapes destination root.");
            }
        }

        private static string ComputeFileHashHex(string path)
        {
            using SHA256 sha256 = SHA256.Create();
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
            byte[] hash = sha256.ComputeHash(stream);
            return Convert.ToHexString(hash);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Deliberately swallow cleanup errors.
            }
        }
    }
}
