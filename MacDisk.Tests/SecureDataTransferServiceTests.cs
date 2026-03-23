using System;
using System.IO;
using MacDisk.Core;
using Xunit;

namespace MacDisc.Tests;

public class SecureDataTransferServiceTests
{
    [Fact]
    public void TransferFile_CopiesAndVerifiesIntegrity_MacToWindows()
    {
        using TempDir source = new TempDir();
        using TempDir destination = new TempDir();
        string sourceFile = Path.Combine(source.Path, "source.bin");
        string destinationFile = Path.Combine(destination.Path, "dest.bin");

        File.WriteAllBytes(sourceFile, CreateDeterministicBytes(1024 * 16));
        var service = new SecureDataTransferService();

        SecureTransferResult result = service.TransferFile(sourceFile, destinationFile, TransferDirection.MacToWindows);

        Assert.True(File.Exists(destinationFile));
        Assert.Equal(1, result.FilesTransferred);
        Assert.Equal(new FileInfo(sourceFile).Length, result.BytesTransferred);
        Assert.False(string.IsNullOrWhiteSpace(result.SourceHashHex));
        Assert.Equal(result.SourceHashHex, result.DestinationHashHex);
    }

    [Fact]
    public void TransferFile_ThrowsWhenDestinationExists_AndOverwriteDisabled()
    {
        using TempDir source = new TempDir();
        using TempDir destination = new TempDir();
        string sourceFile = Path.Combine(source.Path, "a.txt");
        string destinationFile = Path.Combine(destination.Path, "a.txt");

        File.WriteAllText(sourceFile, "source-content");
        File.WriteAllText(destinationFile, "old-content");

        var service = new SecureDataTransferService();

        Assert.Throws<IOException>(() =>
            service.TransferFile(sourceFile, destinationFile, TransferDirection.WindowsToMac, new SecureTransferOptions
            {
                Overwrite = false
            }));
    }

    [Fact]
    public void TransferFile_OverwritesDestination_WhenEnabled()
    {
        using TempDir source = new TempDir();
        using TempDir destination = new TempDir();
        string sourceFile = Path.Combine(source.Path, "a.txt");
        string destinationFile = Path.Combine(destination.Path, "a.txt");

        File.WriteAllText(sourceFile, "new-content");
        File.WriteAllText(destinationFile, "old-content");

        var service = new SecureDataTransferService();
        service.TransferFile(sourceFile, destinationFile, TransferDirection.WindowsToMac, new SecureTransferOptions
        {
            Overwrite = true
        });

        Assert.Equal("new-content", File.ReadAllText(destinationFile));
    }

    [Fact]
    public void TransferFile_ThrowsWhenSourceMissing()
    {
        using TempDir destination = new TempDir();
        var service = new SecureDataTransferService();

        Assert.Throws<FileNotFoundException>(() =>
            service.TransferFile(Path.Combine(destination.Path, "missing.bin"), Path.Combine(destination.Path, "dest.bin"), TransferDirection.MacToWindows));
    }

    [Fact]
    public void TransferFile_ThrowsWhenSourceAndDestinationAreSamePath()
    {
        using TempDir temp = new TempDir();
        string filePath = Path.Combine(temp.Path, "same.bin");
        File.WriteAllBytes(filePath, CreateDeterministicBytes(128));

        var service = new SecureDataTransferService();

        Assert.Throws<InvalidOperationException>(() =>
            service.TransferFile(filePath, filePath, TransferDirection.Unknown));
    }

    [Fact]
    public void TransferDirectory_CopiesNestedFiles_WindowsToMac()
    {
        using TempDir source = new TempDir();
        using TempDir destination = new TempDir();

        string nestedDir = Path.Combine(source.Path, "folder", "deep");
        Directory.CreateDirectory(nestedDir);
        File.WriteAllText(Path.Combine(source.Path, "root.txt"), "root");
        File.WriteAllText(Path.Combine(nestedDir, "nested.txt"), "nested");

        var service = new SecureDataTransferService();
        SecureTransferResult result = service.TransferDirectory(source.Path, destination.Path, TransferDirection.WindowsToMac);

        Assert.Equal(2, result.FilesTransferred);
        Assert.True(File.Exists(Path.Combine(destination.Path, "root.txt")));
        Assert.True(File.Exists(Path.Combine(destination.Path, "folder", "deep", "nested.txt")));
    }

    [Fact]
    public void TransferDirectory_ThrowsWhenSourceDirectoryMissing()
    {
        using TempDir destination = new TempDir();
        var service = new SecureDataTransferService();

        Assert.Throws<DirectoryNotFoundException>(() =>
            service.TransferDirectory(Path.Combine(destination.Path, "missing-src"), destination.Path, TransferDirection.Unknown));
    }

    [Fact]
    public void TransferDirectory_ThrowsWhenDestinationIsInsideSource()
    {
        using TempDir source = new TempDir();
        string destinationInsideSource = Path.Combine(source.Path, "dest");
        Directory.CreateDirectory(destinationInsideSource);
        File.WriteAllText(Path.Combine(source.Path, "a.txt"), "a");

        var service = new SecureDataTransferService();

        Assert.Throws<InvalidOperationException>(() =>
            service.TransferDirectory(source.Path, destinationInsideSource, TransferDirection.WindowsToWindows));
    }

    [Fact]
    public void TransferDirectory_ThrowsWhenSourceIsInsideDestination()
    {
        using TempDir destination = new TempDir();
        string sourceInsideDestination = Path.Combine(destination.Path, "src");
        Directory.CreateDirectory(sourceInsideDestination);
        File.WriteAllText(Path.Combine(sourceInsideDestination, "a.txt"), "a");

        var service = new SecureDataTransferService();

        Assert.Throws<InvalidOperationException>(() =>
            service.TransferDirectory(sourceInsideDestination, destination.Path, TransferDirection.WindowsToWindows));
    }

    [Fact]
    public void TransferFile_BlocksAlternateDataStreams_ByDefault()
    {
        using TempDir source = new TempDir();
        using TempDir destination = new TempDir();

        string sourceFile = Path.Combine(source.Path, "a.txt");
        File.WriteAllText(sourceFile, "data");

        string destinationFile = Path.Combine(destination.Path, "a.txt") + ":stream";
        var service = new SecureDataTransferService();

        Assert.Throws<InvalidOperationException>(() =>
            service.TransferFile(sourceFile, destinationFile, TransferDirection.WindowsToWindows));
    }

    [Fact]
    public void TransferFile_BlocksDevicePaths_ByDefault()
    {
        using TempDir destination = new TempDir();
        var service = new SecureDataTransferService();

        Assert.Throws<InvalidOperationException>(() =>
            service.TransferFile("\\\\.\\PhysicalDrive0", Path.Combine(destination.Path, "x.bin"), TransferDirection.MacToWindows));
    }

    private static byte[] CreateDeterministicBytes(int count)
    {
        byte[] bytes = new byte[count];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(i % 251);
        }

        return bytes;
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; }

        public TempDir()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macdisc-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup.
            }
        }
    }
}
