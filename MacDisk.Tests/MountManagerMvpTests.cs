using MacDisk.Core;
using System.Reflection;
using Xunit;

namespace MacDisc.Tests;

public class MountManagerMvpTests
{
    [Fact]
    public void Mount_InvalidDriveLetter_FailsFast()
    {
        var manager = new MountManager();
        var partition = new MacPartition
        {
            Name = "Sample",
            DevicePath = "\\\\.\\PhysicalDrive2",
            FilesystemType = "APFS"
        };

        bool result = manager.Mount(partition, string.Empty, "*");

        Assert.False(result);
        Assert.Contains("Invalid drive letter", manager.LastMountError);
    }

    [Fact]
    public void Mount_MissingHelperBinary_ReturnsFalse_WithoutThrowing()
    {
        var manager = new MountManager();
        var partition = new MacPartition
        {
            Name = "Sample",
            DevicePath = "\\\\.\\PhysicalDrive2",
            FilesystemType = "APFS"
        };

        bool result = manager.Mount(partition, string.Empty, "E");

        Assert.False(result);
        Assert.False(string.IsNullOrWhiteSpace(manager.LastMountError));
    }

    [Theory]
    [InlineData("password required")]
    [InlineData("unlock failed")]
    [InlineData("filevault auth")]
    public void LooksLikePasswordRequiredFailure_RecognizesKeywords(string message)
    {
        var manager = new MountManager();
        SetLastMountError(manager, message);

        Assert.True(manager.LooksLikePasswordRequiredFailure());
    }

    [Fact]
    public void LooksLikePasswordRequiredFailure_ReturnsFalseForNonCredentialErrors()
    {
        var manager = new MountManager();
        SetLastMountError(manager, "device not present");

        Assert.False(manager.LooksLikePasswordRequiredFailure());
    }

    private static void SetLastMountError(MountManager manager, string message)
    {
        var field = typeof(MountManager).GetField("<LastMountError>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(manager, message);
    }
}
