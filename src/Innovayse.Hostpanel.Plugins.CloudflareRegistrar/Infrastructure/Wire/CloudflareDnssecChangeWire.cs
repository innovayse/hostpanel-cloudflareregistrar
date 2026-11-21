using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body that changes the DNSSEC of a zone, in Cloudflare's JSON. Nothing but the status is sent.</summary>
/// <param name="Status">The status word the DNSSEC should get.</param>
internal sealed record CloudflareDnssecChangeWire([property: JsonPropertyName("status")] string Status);
