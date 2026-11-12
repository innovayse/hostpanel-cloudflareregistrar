using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The body that adds or changes a DNS record, in Cloudflare's JSON. The proxy flag, the comment and every other
/// member are left out, so a change never touches what the plugin does not know about.
/// </summary>
/// <param name="Type">The type word.</param>
/// <param name="Name">The complete name of the record, with the zone name.</param>
/// <param name="Content">The value of the record.</param>
/// <param name="Ttl">The time to live in seconds, where 1 stands for automatic.</param>
/// <param name="Priority">The priority of a mail exchanger, or null for any other type.</param>
internal sealed record CloudflareRecordBodyWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("content")] string Content,
    [property: JsonPropertyName("ttl")] int Ttl,
    [property: JsonPropertyName("priority"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Priority);
