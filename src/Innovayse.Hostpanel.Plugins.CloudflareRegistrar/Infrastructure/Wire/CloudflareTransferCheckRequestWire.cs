using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body of a transfer check, in Cloudflare's JSON.</summary>
/// <param name="Domains">The domains to check; the API accepts 1 to 10.</param>
internal sealed record CloudflareTransferCheckRequestWire(
    [property: JsonPropertyName("domains")] IReadOnlyList<CloudflareTransferCheckDomainWire> Domains);
