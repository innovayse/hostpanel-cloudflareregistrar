using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The answer of a transfer check for one name, in Cloudflare's JSON. The prices are not read.</summary>
/// <param name="Name">The domain name.</param>
/// <param name="Transferable">Whether the domain can be transferred in.</param>
/// <param name="Reasons">Why it cannot; empty when it can. A JSON null element is rejected.</param>
internal sealed record CloudflareTransferCheckedWire(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("transferable")] bool? Transferable,
    [property: JsonPropertyName("reasons")] IReadOnlyList<CloudflareTransferReasonWire?>? Reasons);
