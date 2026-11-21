using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// The answer of a search offers the names that can be registered at the standard tier, and only those.
/// </summary>
public sealed class CloudflareSuggestionReaderTests
{
    /// <summary>Builds the result of a search holding the given entries.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The wire result.</returns>
    private static CloudflareDomainCheckWire Result(params CloudflareCheckedDomainWire?[] entries)
    {
        return new CloudflareDomainCheckWire(entries);
    }

    /// <summary>Registrable standard names are offered in order, with their names in lower case.</summary>
    [Fact]
    public void Read_RegistrableStandardNames_AreOfferedInOrder()
    {
        var names = CloudflareSuggestionReader.Read(
            "Test",
            Result(
                new CloudflareCheckedDomainWire("Coffee.com", true, "standard", null),
                new CloudflareCheckedDomainWire("coffee.dev", true, "standard", null)));

        Assert.Equal(new[] { "coffee.com", "coffee.dev" }, names.Select(name => name.Name));
    }

    /// <summary>
    /// A premium name and a name that is not registrable are left out, and the latter needs no reason.
    /// </summary>
    [Fact]
    public void Read_PremiumAndNotRegistrableNames_AreLeftOut()
    {
        var names = CloudflareSuggestionReader.Read(
            "Test",
            Result(
                new CloudflareCheckedDomainWire("premium.com", true, "premium", null),
                new CloudflareCheckedDomainWire("taken.com", false, null, null),
                new CloudflareCheckedDomainWire("free.com", true, "standard", null)));

        Assert.Equal("free.com", Assert.Single(names).Name);
    }

    /// <summary>
    /// An answer without a list, an empty entry, an entry without a usable name, one that does not say whether it is
    /// registrable, and a tier that is not documented all throw.
    /// </summary>
    [Fact]
    public void Read_NotWhatTheDocumentationDescribes_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareSuggestionReader.Read("Test", new CloudflareDomainCheckWire(null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareSuggestionReader.Read("Test", Result((CloudflareCheckedDomainWire?)null)));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareSuggestionReader.Read(
            "Test",
            Result(new CloudflareCheckedDomainWire(null, true, "standard", null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareSuggestionReader.Read(
            "Test",
            Result(new CloudflareCheckedDomainWire("free.com", null, "standard", null))));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareSuggestionReader.Read(
            "Test",
            Result(new CloudflareCheckedDomainWire("free.com", true, "gold", null))));
    }
}
