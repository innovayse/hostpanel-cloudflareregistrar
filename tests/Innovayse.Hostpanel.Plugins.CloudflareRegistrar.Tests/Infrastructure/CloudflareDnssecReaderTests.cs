using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The DNSSEC of a zone is read strictly: a documented status, and every value while it is active.</summary>
public sealed class CloudflareDnssecReaderTests
{
    /// <summary>Builds the DNSSEC of a zone as Cloudflare writes it.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="keyTag">The key tag.</param>
    /// <param name="algorithm">The algorithm number as a text.</param>
    /// <param name="digestType">The digest type number as a text.</param>
    /// <param name="digest">The digest.</param>
    /// <returns>The wire DNSSEC.</returns>
    private static CloudflareDnssecWire Wire(
        string? status,
        int? keyTag = 42,
        string? algorithm = "13",
        string? digestType = "2",
        string? digest = "ABCDEF")
    {
        return new CloudflareDnssecWire(status, keyTag, algorithm, digestType, digest);
    }

    /// <summary>
    /// An active DNSSEC publishes the one delegation signer record, with its numbers read as numbers.
    /// </summary>
    [Fact]
    public void Read_Active_PublishesTheRecord()
    {
        var dnssec = CloudflareDnssecReader.Read("Test", Wire("active"));

        Assert.Equal(CloudflareDnssecStatus.Active, dnssec.Status);
        Assert.Equal(new RegistrarDsRecord(42, 13, 2, "ABCDEF"), Assert.Single(dnssec.Records));
    }

    /// <summary>In any other status there is no record to publish, even when Cloudflare shows values.</summary>
    /// <param name="word">The status word.</param>
    /// <param name="status">The number of the status.</param>
    [Theory]
    [InlineData("pending", (int)CloudflareDnssecStatus.Pending)]
    [InlineData("disabled", (int)CloudflareDnssecStatus.Disabled)]
    [InlineData("pending-disabled", (int)CloudflareDnssecStatus.PendingDisabled)]
    [InlineData("error", (int)CloudflareDnssecStatus.Error)]
    public void Read_NotActive_PublishesNothing(string word, int status)
    {
        var dnssec = CloudflareDnssecReader.Read("Test", Wire(word));

        Assert.Equal((CloudflareDnssecStatus)status, dnssec.Status);
        Assert.Empty(dnssec.Records);
    }

    /// <summary>A disabled DNSSEC needs none of the values.</summary>
    [Fact]
    public void Read_DisabledWithoutValues_IsRead()
    {
        var dnssec = CloudflareDnssecReader.Read("Test", new CloudflareDnssecWire("disabled", null, null, null, null));

        Assert.Equal(CloudflareDnssecStatus.Disabled, dnssec.Status);
    }

    /// <summary>A status that is not documented, and an active DNSSEC without a usable value, throw.</summary>
    [Fact]
    public void Read_UndocumentedOrIncomplete_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareDnssecReader.Read("Test", Wire("Active")));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareDnssecReader.Read("Test", Wire(null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDnssecReader.Read("Test", Wire("active", keyTag: null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDnssecReader.Read("Test", Wire("active", digest: null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDnssecReader.Read("Test", Wire("active", algorithm: "thirteen")));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDnssecReader.Read("Test", Wire("active", digestType: "-2")));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDnssecReader.Read("Test", Wire("active", algorithm: null)));
    }
}
