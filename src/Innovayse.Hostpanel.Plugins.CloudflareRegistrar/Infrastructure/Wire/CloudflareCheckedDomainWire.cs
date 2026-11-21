using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The answer of a domain check or a search for one name, in Cloudflare's JSON.</summary>
/// <param name="Name">The domain name.</param>
/// <param name="Registrable">Whether the name can be registered through the API.</param>
/// <param name="Tier">The tier word; present for a registrable name.</param>
/// <param name="Reason">The reason word; present for a name that is not registrable.</param>
/// <param name="Pricing">The prices of the name, when Cloudflare gives them.</param>
internal sealed record CloudflareCheckedDomainWire(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("registrable")] bool? Registrable,
    [property: JsonPropertyName("tier")] string? Tier,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("pricing")] CloudflarePricingWire? Pricing = null);
