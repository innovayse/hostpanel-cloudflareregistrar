using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>What Cloudflare holds for one registration of the account.</summary>
/// <param name="Name">The domain.</param>
/// <param name="Status">The status of the registration.</param>
/// <param name="ExpiresAt">
/// When the registration ends, or null while the registration or the transfer is pending, when Cloudflare may not say.
/// </param>
/// <param name="AutoRenew">Whether Cloudflare renews the domain by itself.</param>
/// <param name="Privacy">Whether WHOIS redaction is on.</param>
/// <param name="Locked">Whether the domain is locked for transfer.</param>
internal sealed record CloudflareDomainInfo(
    CloudflareDomainName Name,
    CloudflareDomainStatus Status,
    DateTimeOffset? ExpiresAt,
    bool AutoRenew,
    bool Privacy,
    bool Locked);
