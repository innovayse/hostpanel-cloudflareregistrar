using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The result of a domain check, in Cloudflare's JSON.</summary>
/// <param name="Domains">The answer for each name; an element can be the JSON null and is then rejected.</param>
internal sealed record CloudflareDomainCheckWire(
    [property: JsonPropertyName("domains")] IReadOnlyList<CloudflareCheckedDomainWire?>? Domains);
