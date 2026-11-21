using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The members of a CAA record, in Cloudflare's JSON, as it reads them and as it takes them.</summary>
/// <param name="Flags">The flags, from 0 to 255.</param>
/// <param name="Tag">The property the record controls.</param>
/// <param name="Value">The value of the property.</param>
internal sealed record CloudflareCaaDataWire(
    [property: JsonPropertyName("flags")] int? Flags,
    [property: JsonPropertyName("tag")] string? Tag,
    [property: JsonPropertyName("value")] string? Value);
