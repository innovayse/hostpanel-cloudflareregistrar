using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>
/// The connection picks the environment in one place, fixes the address of the API, and refuses anything that could
/// send a call to another host or put more than the token into a header.
/// </summary>
public sealed class CloudflareConnectionTests
{
    /// <summary>Builds the account the way the host hands it over.</summary>
    /// <param name="accountId">The account identifier.</param>
    /// <param name="token">The token.</param>
    /// <param name="apiUrl">The saved address, or null.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The account.</returns>
    private static RegistrarConnection Raw(
        string? accountId = "023e105f4ecef8ad9ca31a8372d0c353",
        string? token = "token-1",
        string? apiUrl = null,
        bool testMode = false)
    {
        return new RegistrarConnection(accountId, token, apiUrl, null, testMode);
    }

    /// <summary>With the test mode off, the connection uses the live Registrar.</summary>
    [Fact]
    public void TryCreate_TestModeOff_UsesTheLiveRegistrar()
    {
        var connection = CloudflareConnection.TryCreate(Raw());

        Assert.NotNull(connection);
        Assert.Equal(CloudflareEnvironment.Production, connection.Environment);
        Assert.Equal("https://api.cloudflare.com/client/v4/", connection.BaseUri.AbsoluteUri);
    }

    /// <summary>With the test mode on, the connection uses the sandbox on the same host.</summary>
    [Fact]
    public void TryCreate_TestModeOn_UsesTheSandboxOnTheSameHost()
    {
        var connection = CloudflareConnection.TryCreate(Raw(testMode: true));

        Assert.NotNull(connection);
        Assert.Equal(CloudflareEnvironment.Sandbox, connection.Environment);
        Assert.Equal("https://api.cloudflare.com/client/v4/", connection.BaseUri.AbsoluteUri);
    }

    /// <summary>A saved address that names the API is accepted, but the connection keeps the fixed one.</summary>
    /// <param name="apiUrl">The saved address.</param>
    [Theory]
    [InlineData("https://api.cloudflare.com")]
    [InlineData(" https://API.cloudflare.com/ ")]
    [InlineData("https://api.cloudflare.com/client/v4")]
    [InlineData("https://api.cloudflare.com/client/v4/")]
    [InlineData("")]
    [InlineData("  ")]
    public void TryCreate_AddressOfTheApi_IsAcceptedAndNeverUsed(string apiUrl)
    {
        var connection = CloudflareConnection.TryCreate(Raw(apiUrl: apiUrl));

        Assert.NotNull(connection);
        Assert.Equal("https://api.cloudflare.com/client/v4/", connection.BaseUri.AbsoluteUri);
    }

    /// <summary>A saved address that is anything but the plain https address of the API host is refused.</summary>
    /// <param name="apiUrl">The saved address.</param>
    [Theory]
    [InlineData("http://api.cloudflare.com")]
    [InlineData("https://api.cloudflare.com:8443")]
    [InlineData("https://user:pass@api.cloudflare.com")]
    [InlineData("https://api.cloudflare.com/client/v5/")]
    [InlineData("https://api.cloudflare.com/other")]
    [InlineData("https://api.cloudflare.com/?x=1")]
    [InlineData("https://api.cloudflare.com/#top")]
    [InlineData("https://api.cloudflare.com.evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("not an address")]
    public void TryCreate_OtherAddress_IsRefused(string apiUrl)
    {
        Assert.Null(CloudflareConnection.TryCreate(Raw(apiUrl: apiUrl)));
    }

    /// <summary>
    /// A missing account identifier or token is refused, and so is one with a character that does not belong in a path
    /// or a header.
    /// </summary>
    /// <param name="accountId">The account identifier.</param>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData(null, "token")]
    [InlineData("account", null)]
    [InlineData("", "token")]
    [InlineData("account", "  ")]
    [InlineData("acc ount", "token")]
    [InlineData("account/zones", "token")]
    [InlineData("account?x=1", "token")]
    [InlineData("account", "to ken")]
    [InlineData("account", "to:ken")]
    [InlineData("account", "token\r\nX-Evil: 1")]
    [InlineData("account", "tok\nen")]
    [InlineData("accóunt", "token")]
    [InlineData("account", "tokén")]
    public void TryCreate_BadCredentials_IsRefused(string? accountId, string? token)
    {
        Assert.Null(CloudflareConnection.TryCreate(Raw(accountId: accountId, token: token)));
    }

    /// <summary>The account identifier is at most 32 characters, as documented, and the token at most 128.</summary>
    [Fact]
    public void TryCreate_Lengths_AreBounded()
    {
        Assert.NotNull(CloudflareConnection.TryCreate(Raw(accountId: new string('a', 32))));
        Assert.Null(CloudflareConnection.TryCreate(Raw(accountId: new string('a', 33))));
        Assert.NotNull(CloudflareConnection.TryCreate(Raw(token: new string('t', 128))));
        Assert.Null(CloudflareConnection.TryCreate(Raw(token: new string('t', 129))));
    }

    /// <summary>A token may use hyphens and underscores, as the documented token formats do.</summary>
    [Fact]
    public void TryCreate_TokenWithHyphenAndUnderscore_IsAccepted()
    {
        Assert.NotNull(CloudflareConnection.TryCreate(Raw(token: "cfat_abc-DEF_123")));
    }

    /// <summary>An identifier is made of letters and digits only, so it can never add a segment to a path.</summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it is an identifier.</param>
    [Theory]
    [InlineData("zone0001", true)]
    [InlineData("023E105F", true)]
    [InlineData("", false)]
    [InlineData("a-b", false)]
    [InlineData("a/b", false)]
    [InlineData("..", false)]
    [InlineData("a b", false)]
    public void IsIdentifier_Text_IsLettersAndDigitsOnly(string text, bool expected)
    {
        Assert.Equal(expected, CloudflareConnection.IsIdentifier(text));
    }

    /// <summary>The printed form of the connection hides the account identifier and the token.</summary>
    [Fact]
    public void ToString_Connection_HidesTheAccountAndTheToken()
    {
        var raw = Raw(accountId: "visibleaccountmarker", token: "visible-token-marker");
        var connection = CloudflareConnection.TryCreate(raw);

        var text = connection?.ToString() ?? string.Empty;

        Assert.DoesNotContain("visibleaccountmarker", text, StringComparison.Ordinal);
        Assert.DoesNotContain("visible-token-marker", text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }
}
