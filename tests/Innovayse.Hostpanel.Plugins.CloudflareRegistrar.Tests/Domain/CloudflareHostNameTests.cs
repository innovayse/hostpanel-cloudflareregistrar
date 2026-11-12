using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>Domain names and record names are checked before they are sent or put into an address.</summary>
public sealed class CloudflareHostNameTests
{
    /// <summary>The apex sign, labels, a wildcard and an underscore label are record names.</summary>
    /// <param name="host">The record name.</param>
    [Theory]
    [InlineData("@")]
    [InlineData("www")]
    [InlineData("*")]
    [InlineData("*.shop")]
    [InlineData("_dmarc")]
    [InlineData("mail.eu")]
    public void IsRecordName_ValidName_IsAccepted(string host)
    {
        Assert.True(CloudflareHostName.IsRecordName(host));
    }

    /// <summary>A name that is empty, has an empty label or could change the path is not a record name.</summary>
    /// <param name="host">The record name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a..b")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("a?b")]
    [InlineData("%2e%2e")]
    [InlineData("w*w")]
    public void IsRecordName_UnsafeName_IsRefused(string? host)
    {
        Assert.False(CloudflareHostName.IsRecordName(host));
    }

    /// <summary>A record name relative to the zone becomes the complete name Cloudflare wants.</summary>
    /// <param name="host">The relative name.</param>
    /// <param name="expected">The complete name.</param>
    [Theory]
    [InlineData("@", "example.com")]
    [InlineData("www", "www.example.com")]
    [InlineData("WWW", "www.example.com")]
    [InlineData("a.b", "a.b.example.com")]
    [InlineData("*", "*.example.com")]
    public void Qualify_RelativeName_AddsTheZoneName(string host, string expected)
    {
        Assert.Equal(expected, CloudflareHostName.Qualify(host, "example.com"));
    }

    /// <summary>A complete name of a record becomes the name relative to the zone again.</summary>
    /// <param name="name">The complete name.</param>
    /// <param name="expected">The relative name, or null when the name is not in the zone.</param>
    [Theory]
    [InlineData("example.com", "@")]
    [InlineData("WWW.Example.com", "www")]
    [InlineData("a.b.example.com", "a.b")]
    [InlineData("example.org", null)]
    [InlineData("notexample.com", null)]
    [InlineData(".example.com", null)]
    public void Relative_CompleteName_DropsTheZoneName(string name, string? expected)
    {
        Assert.Equal(expected, CloudflareHostName.Relative(name, "example.com"));
    }

    /// <summary>A domain name is put in lower case without a trailing dot and needs two valid labels.</summary>
    /// <param name="text">The text the host sent.</param>
    /// <param name="expected">The canonical form, or null when the text is refused.</param>
    [Theory]
    [InlineData("Example.COM.", "example.com")]
    [InlineData(" a.b.c ", "a.b.c")]
    [InlineData("com", null)]
    [InlineData("a b.com", null)]
    [InlineData(null, null)]
    public void Normalize_Text_GivesTheCanonicalFormOrNothing(string? text, string? expected)
    {
        Assert.Equal(expected, CloudflareHostName.Normalize(text));
    }
}
