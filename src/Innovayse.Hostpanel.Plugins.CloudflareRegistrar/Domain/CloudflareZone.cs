namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The DNS zone Cloudflare holds for a domain of the account.</summary>
/// <param name="Id">The identifier of the zone, which goes into the path of the record calls.</param>
/// <param name="Name">The domain the zone serves.</param>
internal sealed record CloudflareZone(string Id, CloudflareDomainName Name);
