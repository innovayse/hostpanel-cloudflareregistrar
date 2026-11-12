using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body of a domain check, in Cloudflare's JSON.</summary>
/// <param name="Domains">The names to check; the API accepts 1 to 20.</param>
internal sealed record CloudflareDomainCheckRequestWire(
    [property: JsonPropertyName("domains")] IReadOnlyList<string> Domains);
