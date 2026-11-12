using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body of an update of a registration, in Cloudflare's JSON. The API updates this setting only.</summary>
/// <param name="AutoRenew">Whether Cloudflare renews the domain by itself.</param>
internal sealed record CloudflareAutoRenewWire([property: JsonPropertyName("auto_renew")] bool AutoRenew);
