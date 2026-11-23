using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The DNSSEC of a zone, in Cloudflare's JSON. Only the status and the delegation values are read.</summary>
/// <param name="Status">The status word.</param>
/// <param name="KeyTag">The key tag of the signing key.</param>
/// <param name="Algorithm">The algorithm number, which Cloudflare writes as a text such as <c>13</c>.</param>
/// <param name="DigestType">The digest type number, which Cloudflare writes as a text such as <c>2</c>.</param>
/// <param name="Digest">The digest of the signing key, in hexadecimal.</param>
internal sealed record CloudflareDnssecWire(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("key_tag")] int? KeyTag,
    [property: JsonPropertyName("algorithm")] string? Algorithm,
    [property: JsonPropertyName("digest_type")] string? DigestType,
    [property: JsonPropertyName("digest")] string? Digest);
