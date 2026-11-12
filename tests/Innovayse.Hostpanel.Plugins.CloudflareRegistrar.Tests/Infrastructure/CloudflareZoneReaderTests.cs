using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The zone of a domain is found in a page of zones, and its identifier is checked before use.</summary>
public sealed class CloudflareZoneReaderTests
{
    /// <summary>The domain every test asks about.</summary>
    private static readonly CloudflareDomainName Domain = new("example.com");

    /// <summary>Builds a page holding the given zones.</summary>
    /// <param name="zones">The zones.</param>
    /// <returns>The page.</returns>
    private static CloudflarePageWire<CloudflareZoneWire> Page(params CloudflareZoneWire?[] zones)
    {
        return new CloudflarePageWire<CloudflareZoneWire>(zones, null);
    }

    /// <summary>The zone of the domain is found among other zones, and null elements are ignored.</summary>
    [Fact]
    public void Read_ZoneAmongOthers_IsFound()
    {
        var page = Page(new CloudflareZoneWire("z9", "other.com"), null, new CloudflareZoneWire("z1", "Example.com"));

        var zone = CloudflareZoneReader.Read("Test", Domain, page);

        Assert.Equal(new CloudflareZone("z1", Domain), zone);
    }

    /// <summary>A page without the zone of the domain, or without any result, finds none.</summary>
    [Fact]
    public void Read_NoZoneForTheDomain_FindsNone()
    {
        Assert.Null(CloudflareZoneReader.Read("Test", Domain, Page()));
        Assert.Null(CloudflareZoneReader.Read("Test", Domain, Page(new CloudflareZoneWire("z9", "other.com"))));
        Assert.Null(CloudflareZoneReader.Read("Test", Domain, new CloudflarePageWire<CloudflareZoneWire>(null, null)));
    }

    /// <summary>Two zones for one name, or an identifier that cannot be used in a path, are refused.</summary>
    [Fact]
    public void Read_AmbiguousOrUnusableIdentifier_Throws()
    {
        var twice = Page(new CloudflareZoneWire("z1", "example.com"), new CloudflareZoneWire("z2", "example.com"));

        Assert.Throws<CloudflareUnavailableException>(() => CloudflareZoneReader.Read("Test", Domain, twice));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareZoneReader.Read("Test", Domain, Page(new CloudflareZoneWire("../x", "example.com"))));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareZoneReader.Read("Test", Domain, Page(new CloudflareZoneWire(null, "example.com"))));
    }
}
