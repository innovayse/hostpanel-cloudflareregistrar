using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>An extension as Cloudflare describes it, in its JSON. Only the registration schema is read.</summary>
/// <param name="RegistrationSchema">What a registration on this extension has to carry.</param>
internal sealed record CloudflareExtensionWire(
    [property: JsonPropertyName("registration_schema")] CloudflareSchemaWire? RegistrationSchema);
