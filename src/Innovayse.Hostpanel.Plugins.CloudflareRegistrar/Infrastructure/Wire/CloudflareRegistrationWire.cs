using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>A registration of the account, in Cloudflare's JSON.</summary>
/// <param name="DomainName">The domain name.</param>
/// <param name="Status">The status word.</param>
/// <param name="ExpiresAt">When the registration ends; null or missing while it is pending.</param>
/// <param name="AutoRenew">Whether Cloudflare renews the domain by itself.</param>
/// <param name="PrivacyMode">The privacy mode word.</param>
/// <param name="Locked">Whether the domain is locked for transfer.</param>
internal sealed record CloudflareRegistrationWire(
    [property: JsonPropertyName("domain_name")] string? DomainName,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("expires_at")] DateTimeOffset? ExpiresAt,
    [property: JsonPropertyName("auto_renew")] bool? AutoRenew,
    [property: JsonPropertyName("privacy_mode")] string? PrivacyMode,
    [property: JsonPropertyName("locked")] bool? Locked);
