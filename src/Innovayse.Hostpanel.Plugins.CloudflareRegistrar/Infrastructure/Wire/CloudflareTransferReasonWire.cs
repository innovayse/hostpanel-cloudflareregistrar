using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>One reason of a transfer check, in Cloudflare's JSON.</summary>
/// <param name="Code">The reason word.</param>
internal sealed record CloudflareTransferReasonWire([property: JsonPropertyName("code")] string? Code);
