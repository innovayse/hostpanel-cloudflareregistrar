using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>A DNS record as Cloudflare returns it. Every member the plugin does not use is left unread.</summary>
/// <param name="Id">The identifier of the record.</param>
/// <param name="Type">The type word.</param>
/// <param name="Name">The complete name of the record.</param>
/// <param name="Content">The value of the record.</param>
/// <param name="Ttl">The time to live in seconds, where 1 stands for automatic.</param>
/// <param name="Priority">The priority; Cloudflare may return it for a type that has none.</param>
/// <param name="Proxied">Whether Cloudflare proxies the record.</param>
/// <param name="Comment">The note kept with the record, or null for none.</param>
/// <param name="Data">The members of a CAA record, which Cloudflare also returns for it.</param>
internal sealed record CloudflareRecordWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("content")] string? Content,
    [property: JsonPropertyName("ttl")] int? Ttl,
    [property: JsonPropertyName("priority")] int? Priority,
    [property: JsonPropertyName("proxied")] bool? Proxied = null,
    [property: JsonPropertyName("comment")] string? Comment = null,
    [property: JsonPropertyName("data")] CloudflareCaaDataWire? Data = null);
