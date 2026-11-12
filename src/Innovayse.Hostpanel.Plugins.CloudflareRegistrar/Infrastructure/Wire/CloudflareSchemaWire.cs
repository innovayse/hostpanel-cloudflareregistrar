using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The JSON Schema Cloudflare publishes for the registration of an extension, read for the two things the plugin
/// needs to know: which members the schema defines and which it requires. Nothing else in it is read.
/// </summary>
/// <param name="Properties">The members the schema defines, by name; their own schemas are left unread.</param>
/// <param name="Required">The names of the members the schema requires.</param>
internal sealed record CloudflareSchemaWire(
    [property: JsonPropertyName("properties")] IReadOnlyDictionary<string, JsonElement>? Properties,
    [property: JsonPropertyName("required")] IReadOnlyList<string?>? Required);
