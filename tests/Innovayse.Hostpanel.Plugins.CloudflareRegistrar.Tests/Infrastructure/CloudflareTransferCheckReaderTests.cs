using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The answer of a transfer check is read strictly, for the one name that was asked about.</summary>
public sealed class CloudflareTransferCheckReaderTests
{
    /// <summary>The domain every test asks about.</summary>
    private static readonly CloudflareDomainName Domain = new("example.com");

    /// <summary>Builds the result of a check for one name.</summary>
    /// <param name="name">The name of the entry.</param>
    /// <param name="transferable">The flag of the entry.</param>
    /// <param name="codes">The reason words of the entry.</param>
    /// <returns>The wire result.</returns>
    private static CloudflareTransferCheckWire Result(string name, bool? transferable, params string?[] codes)
    {
        var reasons = codes.Select(code => new CloudflareTransferReasonWire(code)).ToList();
        var entry = new CloudflareTransferCheckedWire(name, transferable, reasons);
        var domains = new Dictionary<string, CloudflareTransferCheckedWire?> { [name] = entry };
        return new CloudflareTransferCheckWire(domains);
    }

    /// <summary>A transferable domain has no reasons.</summary>
    [Fact]
    public void Read_Transferable_HasNoReasons()
    {
        var check = CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", true));

        Assert.True(check.IsTransferable);
        Assert.Empty(check.Reasons);
    }

    /// <summary>A domain that cannot be transferred carries every documented reason it was given.</summary>
    [Fact]
    public void Read_NotTransferable_CarriesTheReasons()
    {
        var wire = Result("example.com", false, "domain_locked", "invalid_auth_code");

        var check = CloudflareTransferCheckReader.Read("Test", Domain, wire);

        Assert.False(check.IsTransferable);
        Assert.Equal(
            new[] { CloudflareTransferReason.DomainLocked, CloudflareTransferReason.InvalidAuthCode },
            check.Reasons);
    }

    /// <summary>
    /// An answer without the name, without the flag, with a flag that contradicts the reasons, with a word that is not
    /// documented or with an empty element is refused.
    /// </summary>
    [Fact]
    public void Read_MissingContradictoryOrUndocumented_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, new CloudflareTransferCheckWire(null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("other.com", true)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", true, "domain_locked")));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", false)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", false, "bad_luck")));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareTransferCheckReader.Read("Test", Domain, Result("example.com", false, [null])));
    }
}
