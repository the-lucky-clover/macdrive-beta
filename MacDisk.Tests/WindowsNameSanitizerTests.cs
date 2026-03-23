using MacDisk.Core;
using Xunit;

namespace MacDisc.Tests;

public class WindowsNameSanitizerTests
{
    [Theory]
    [InlineData("normal.txt", "normal.txt")]
    [InlineData("trailing. ", "trailing")]
    [InlineData("a<b>c.txt", "a_b_c.txt")]
    [InlineData("a:b.txt", "a_b.txt")]
    [InlineData("..", "_")]
    [InlineData(".", "_")]
    [InlineData("", "_")]
    [InlineData("CON", "CON_")]
    [InlineData("CON.txt", "CON.txt_")]
    [InlineData("LPT1", "LPT1_")]
    public void SanitizeSegment_ProducesWindowsSafeNames(string input, string expected)
    {
        string actual = WindowsNameSanitizer.SanitizeSegment(input);
        Assert.Equal(expected, actual);
    }
}
