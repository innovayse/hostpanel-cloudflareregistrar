using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The result of a transfer check, in Cloudflare's JSON.</summary>
/// <param name="Domains">The answer for each name, keyed by the name; a value can be the JSON null.</param>
internal sealed record CloudflareTransferCheckWire(
    [property: JsonPropertyName("domains")] IReadOnlyDictionary<string, CloudflareTransferCheckedWire?>? Domains);
