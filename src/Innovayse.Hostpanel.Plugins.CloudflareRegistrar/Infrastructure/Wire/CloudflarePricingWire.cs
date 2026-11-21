using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The prices of a name in the answer of a domain check or a search, in Cloudflare's JSON.</summary>
/// <param name="Currency">The ISO 4217 code of the currency.</param>
/// <param name="RegistrationCost">The price of a registration, as a decimal text such as <c>8.57</c>.</param>
/// <param name="RenewalCost">The price of a renewal, as a decimal text.</param>
internal sealed record CloudflarePricingWire(
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("registration_cost")] string? RegistrationCost,
    [property: JsonPropertyName("renewal_cost")] string? RenewalCost);
