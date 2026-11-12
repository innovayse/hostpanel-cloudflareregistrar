using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>A zone, in Cloudflare's JSON.</summary>
/// <param name="Id">The identifier of the zone.</param>
/// <param name="Name">The domain the zone serves.</param>
internal sealed record CloudflareZoneWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);
