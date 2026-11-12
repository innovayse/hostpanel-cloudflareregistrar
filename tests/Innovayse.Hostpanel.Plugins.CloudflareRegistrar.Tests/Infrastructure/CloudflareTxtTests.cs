using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The text of a TXT record is written as one quoted character string and read back from any number.</summary>
public sealed class CloudflareTxtTests
{
    /// <summary>Plain text is written between quotes, with a quote or a backslash escaped.</summary>
    /// <param name="text">The plain text.</param>
    /// <param name="expected">The quoted form.</param>
    [Theory]
    [InlineData("v=spf1 -all", "\"v=spf1 -all\"")]
    [InlineData("", "\"\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("a\\b", "\"a\\\\b\"")]
    public void Quoted_PlainText_IsOneEscapedString(string text, string expected)
    {
        Assert.Equal(expected, CloudflareTxt.Quoted(text));
    }

    /// <summary>What was written reads back as the same text.</summary>
    /// <param name="text">The plain text.</param>
    [Theory]
    [InlineData("v=spf1 include:example.com -all")]
    [InlineData("")]
    [InlineData("say \"hi\" and \\ go")]
    public void Unquoted_OfQuoted_IsTheOriginalText(string text)
    {
        Assert.Equal(text, CloudflareTxt.Unquoted(CloudflareTxt.Quoted(text)));
    }

    /// <summary>Several quoted strings, as Cloudflare splits a long text, are joined without a separator.</summary>
    [Fact]
    public void Unquoted_SeveralStrings_AreJoined()
    {
        Assert.Equal("abcdef", CloudflareTxt.Unquoted("\"abc\" \"def\""));
        Assert.Equal("abcdef", CloudflareTxt.Unquoted("  \"abc\"\t\"def\"  "));
    }

    /// <summary>Content that is not made of quoted strings, or escapes something else, is not read.</summary>
    /// <param name="content">The content.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("v=spf1 -all")]
    [InlineData("\"unterminated")]
    [InlineData("\"abc\" tail")]
    [InlineData("\"bad \\n escape\"")]
    [InlineData("\"ends with a backslash\\")]
    public void Unquoted_NotQuotedStrings_IsNotRead(string content)
    {
        Assert.Null(CloudflareTxt.Unquoted(content));
    }
}
