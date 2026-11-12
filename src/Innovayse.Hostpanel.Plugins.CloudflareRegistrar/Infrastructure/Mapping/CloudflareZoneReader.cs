using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Finds the zone of a domain in a page of zones. The identifier of a zone goes into the path of later calls, so it is
/// checked here and an identifier of an unexpected shape is not used.
/// </summary>
internal static class CloudflareZoneReader
{
    /// <summary>Picks the zone of a domain out of a page of zones.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="domain">The domain that was asked for.</param>
    /// <param name="page">The page as Cloudflare wrote it.</param>
    /// <returns>The zone, or null when the page holds no zone for the domain.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The page holds more than one zone for the domain, or the zone has an identifier that is not one.
    /// </exception>
    public static CloudflareZone? Read(
        string operation,
        CloudflareDomainName domain,
        CloudflarePageWire<CloudflareZoneWire> page)
    {
        var matches = (page.Result ?? [])
            .OfType<CloudflareZoneWire>()
            .Where(zone => CloudflareDomainName.TryParse(zone.Name) == domain)
            .ToList();
        if (matches.Count == 0)
        {
            return null;
        }

        if (matches.Count > 1 || matches[0].Id is not { } id || !CloudflareConnection.IsIdentifier(id))
        {
            throw new CloudflareUnavailableException(
                operation,
                CloudflareFailureKind.Unexpected,
                detail: "the answer holds no single zone with a usable identifier");
        }

        return new CloudflareZone(id, domain);
    }
}
