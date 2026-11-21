using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The answer of a domain check is read strictly, for the one name that was asked about.</summary>
public sealed class CloudflareAvailabilityReaderTests
{
    /// <summary>The domain every test asks about.</summary>
    private static readonly CloudflareDomainName Domain = new("example.com");

    /// <summary>Builds the result of a check holding the given entries.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The wire result.</returns>
    private static CloudflareDomainCheckWire Result(params CloudflareCheckedDomainWire?[] entries)
    {
        return new CloudflareDomainCheckWire(entries);
    }

    /// <summary>A registrable name at the standard tier is registrable.</summary>
    [Fact]
    public void Read_RegistrableStandard_IsRegistrable()
    {
        var wire = Result(new CloudflareCheckedDomainWire("example.com", true, "standard", null));

        Assert.True(CloudflareAvailabilityReader.Read("Test", Domain, wire).IsRegistrable);
    }

    /// <summary>A registrable name at the premium tier is not registrable through the API.</summary>
    [Fact]
    public void Read_RegistrablePremium_IsAPremiumRefusal()
    {
        var wire = Result(new CloudflareCheckedDomainWire("example.com", true, "premium", null));

        var availability = CloudflareAvailabilityReader.Read("Test", Domain, wire);

        Assert.False(availability.IsRegistrable);
        Assert.Equal(CloudflareUnavailableReason.DomainPremium, availability.Reason);
    }

    /// <summary>A name that is not registrable carries the documented reason.</summary>
    [Fact]
    public void Read_NotRegistrable_CarriesTheReason()
    {
        var wire = Result(new CloudflareCheckedDomainWire("example.com", false, null, "domain_unavailable"));

        var availability = CloudflareAvailabilityReader.Read("Test", Domain, wire);

        Assert.Equal(CloudflareUnavailableReason.DomainUnavailable, availability.Reason);
    }

    /// <summary>The entry of the name is found among others, whatever the case of the name in the answer.</summary>
    [Fact]
    public void Read_SeveralEntries_PicksTheNameAskedAbout()
    {
        var wire = Result(
            new CloudflareCheckedDomainWire("other.com", false, null, "domain_unavailable"),
            null,
            new CloudflareCheckedDomainWire("EXAMPLE.com", true, "standard", null));

        Assert.True(CloudflareAvailabilityReader.Read("Test", Domain, wire).IsRegistrable);
    }

    /// <summary>
    /// An answer without the name, without the flag, without a reason or a tier, or with a word that is not documented
    /// is refused, and nothing is guessed.
    /// </summary>
    [Fact]
    public void Read_MissingOrUndocumented_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareAvailabilityReader.Read("Test", Domain, new CloudflareDomainCheckWire(null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareAvailabilityReader.Read("Test", Domain, Result()));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("other.com", true, "standard", null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("example.com", null, "standard", null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("example.com", false, null, null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("example.com", false, null, "taken_by_someone"))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("example.com", true, null, null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareAvailabilityReader.Read(
            "Test",
            Domain,
            Result(new CloudflareCheckedDomainWire("example.com", true, "gold", null))));
    }

    /// <summary>A premium name carries the price Cloudflare gives, exactly.</summary>
    [Fact]
    public void Read_PremiumWithPricing_CarriesThePrice()
    {
        var pricing = new CloudflarePricingWire("USD", "1250.00", "1250.00");
        var wire = Result(new CloudflareCheckedDomainWire("example.com", true, "premium", null, pricing));

        var availability = CloudflareAvailabilityReader.Read("Test", Domain, wire);

        Assert.Equal(CloudflareUnavailableReason.DomainPremium, availability.Reason);
        Assert.Equal(new RegistrarPremiumPrice("USD", 1250.00m, 1250.00m), availability.PremiumPrice);
    }

    /// <summary>A premium name without prices has no price, and a standard name never has one.</summary>
    [Fact]
    public void Read_PremiumWithoutPricingAndStandardWithPricing_HaveNoPrice()
    {
        var pricing = new CloudflarePricingWire("USD", "10.11", "10.11");
        var premium = Result(new CloudflareCheckedDomainWire("example.com", true, "premium", null));
        var standard = Result(new CloudflareCheckedDomainWire("example.com", true, "standard", null, pricing));

        Assert.Null(CloudflareAvailabilityReader.Read("Test", Domain, premium).PremiumPrice);
        Assert.Null(CloudflareAvailabilityReader.Read("Test", Domain, standard).PremiumPrice);
    }

    /// <summary>Prices of a premium name that cannot be read leave the answer with its reason and no price.</summary>
    [Fact]
    public void Read_PremiumWithUnreadablePricing_HasNoPrice()
    {
        var pricing = new CloudflarePricingWire("USD", "ten", "10.11");
        var wire = Result(new CloudflareCheckedDomainWire("example.com", true, "premium", null, pricing));

        var availability = CloudflareAvailabilityReader.Read("Test", Domain, wire);

        Assert.Equal(CloudflareUnavailableReason.DomainPremium, availability.Reason);
        Assert.Null(availability.PremiumPrice);
    }
}
