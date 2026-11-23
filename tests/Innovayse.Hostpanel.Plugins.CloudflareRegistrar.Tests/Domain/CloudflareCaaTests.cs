using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>The text of a CAA record is read and written in one place, as flags, tag and value.</summary>
public sealed class CloudflareCaaTests
{
    /// <summary>A quoted value, an unquoted value and a quoted value with spaces are read.</summary>
    /// <param name="text">The text.</param>
    /// <param name="flags">The flags it holds.</param>
    /// <param name="tag">The tag it holds, in lower case.</param>
    /// <param name="value">The value it holds, without quotes.</param>
    [Theory]
    [InlineData("0 issue \"ca.example\"", 0, "issue", "ca.example")]
    [InlineData("128 issuewild ca.example", 128, "issuewild", "ca.example")]
    [InlineData("0 ISSUE \"ca.example; account=1\"", 0, "issue", "ca.example; account=1")]
    [InlineData("  0   iodef   \"mailto:ops@example.test\"  ", 0, "iodef", "mailto:ops@example.test")]
    [InlineData("0 issue \"\"", 0, "issue", "")]
    public void TryParse_ValidText_IsRead(string text, int flags, string tag, string value)
    {
        Assert.Equal(new CloudflareCaa(flags, tag, value), CloudflareCaa.TryParse(text));
    }

    /// <summary>
    /// Text without three parts, with flags out of range or a tag that is not a word is not a CAA record.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0 issue")]
    [InlineData("256 issue \"ca.example\"")]
    [InlineData("-1 issue \"ca.example\"")]
    [InlineData("x issue \"ca.example\"")]
    [InlineData("0 is-sue \"ca.example\"")]
    [InlineData("0 issue two words")]
    [InlineData("0 issue \"a\"b\"")]
    [InlineData("0 issue \"unclosed")]
    public void TryParse_InvalidText_IsNull(string? text)
    {
        Assert.Null(CloudflareCaa.TryParse(text));
    }

    /// <summary>The text is written with single spaces and the value in quotes, and reads back the same.</summary>
    [Fact]
    public void ToText_Content_IsWrittenWithQuotesAndReadsBack()
    {
        var caa = new CloudflareCaa(0, "issue", "ca.example");

        Assert.Equal("0 issue \"ca.example\"", caa.ToText());
        Assert.Equal(caa, CloudflareCaa.TryParse(caa.ToText()));
    }
}
