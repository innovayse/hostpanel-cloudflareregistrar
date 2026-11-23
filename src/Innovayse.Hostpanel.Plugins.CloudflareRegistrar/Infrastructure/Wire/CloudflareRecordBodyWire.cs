using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The body that adds or changes a DNS record, in Cloudflare's JSON. A member the host did not state is left out, so a
/// change never touches what the host did not name.
/// </summary>
/// <param name="Type">The type word.</param>
/// <param name="Name">The complete name of the record, with the zone name.</param>
/// <param name="Content">The value of the record, or null for a CAA record, which is written with its data.</param>
/// <param name="Ttl">The time to live in seconds, where 1 stands for automatic.</param>
/// <param name="Priority">The priority of a mail exchanger, or null for any other type.</param>
/// <param name="Proxied">Whether Cloudflare should proxy the record, or null to leave it as it is.</param>
/// <param name="Comment">The note to keep with the record, or null to leave it as it is.</param>
/// <param name="Data">The members of a CAA record, or null for any other type.</param>
internal sealed record CloudflareRecordBodyWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("content"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Content,
    [property: JsonPropertyName("ttl")] int Ttl,
    [property: JsonPropertyName("priority"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Priority,
    [property: JsonPropertyName("proxied"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? Proxied = null,
    [property: JsonPropertyName("comment"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Comment = null,
    [property: JsonPropertyName("data"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CloudflareCaaDataWire? Data = null);
