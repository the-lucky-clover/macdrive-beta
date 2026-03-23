using System;
using System.Collections.Generic;
using MacDisk.Core;
using Xunit;

namespace MacDisc.Tests;

public class MountSecurityTests
{
    [Theory]
    [InlineData("e", "E")]
    [InlineData("E", "E")]
    [InlineData(" e:", "E")]
    [InlineData("z", "Z")]
    [InlineData(" Z ", "Z")]
    public void NormalizeDriveLetter_ValidInputs_ReturnUppercaseLetter(string input, string expected)
    {
        var result = MountSecurity.NormalizeDriveLetter(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1")]
    [InlineData("*")]
    [InlineData("::")]
    public void NormalizeDriveLetter_InvalidInputs_ReturnEmpty(string input)
    {
        var result = MountSecurity.NormalizeDriveLetter(input);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void SanitizeForLog_RemovesControlCharacters_AndNewLines()
    {
        string raw = "line1\r\nline2\t\u0001end";
        string sanitized = MountSecurity.SanitizeForLog(raw);

        Assert.Equal("line1  line2 end", sanitized);
    }

    [Fact]
    public void SanitizeForLog_TruncatesWhenOverMaxLength()
    {
        string raw = new string('A', 40);
        string sanitized = MountSecurity.SanitizeForLog(raw, 8);

        Assert.Equal("AAAAAAAA...", sanitized);
    }

    [Theory]
    [InlineData("password required", true)]
    [InlineData("needs PASSphrase", true)]
    [InlineData("volume is encrypted", true)]
    [InlineData("filevault key needed", true)]
    [InlineData("authentication failed", true)]
    [InlineData("unlock failed", true)]
    [InlineData("disk not found", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void LooksLikePasswordRequiredFailure_DetectsKeywordSignals(string? message, bool expected)
    {
        bool result = MountSecurity.LooksLikePasswordRequiredFailure(message);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildCommandPreview_RedactsPasswordValue()
    {
        var args = new List<string>
        {
            "-f", "1", "-p", "SuperSecret123", "\\\\.\\PhysicalDrive2", "E:"
        };

        string preview = MountSecurity.BuildCommandPreview("fsapfsmount.exe", args, "SuperSecret123");

        Assert.Contains("-p ********", preview);
        Assert.DoesNotContain("SuperSecret123", preview);
        Assert.Contains("PhysicalDrive2", preview);
    }

    [Fact]
    public void BuildCommandPreview_DoesNotRedact_WhenPasswordIsEmpty()
    {
        var args = new List<string> { "-f", "1", "\\\\.\\PhysicalDrive2", "E:" };

        string preview = MountSecurity.BuildCommandPreview("fsapfsmount.exe", args, string.Empty);

        Assert.Contains("fsapfsmount.exe", preview);
        Assert.Contains("PhysicalDrive2", preview);
    }

    [Fact]
    public void GetMountHelperCandidates_ForApfs_IncludesPreferredHelpers()
    {
        var candidates = MountSecurity.GetMountHelperCandidates("APFS");

        Assert.Contains("fsapfsmount.exe", candidates);
        Assert.Contains("apfs-fuse.exe", candidates);
    }

    [Fact]
    public void GetMountHelperCandidates_ForHfs_IncludesFallbackHelpers()
    {
        var candidates = MountSecurity.GetMountHelperCandidates("HFS+");

        Assert.Contains("fshfsmount.exe", candidates);
        Assert.Contains("hfsmount.exe", candidates);
        Assert.Contains("hfsplusmount.exe", candidates);
    }
}
