using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The envelope of an answer that carries one thing, in Cloudflare's JSON.</summary>
/// <typeparam name="T">The wire type of what the answer carries.</typeparam>
/// <param name="Result">What the answer carries; null when the member is missing or the JSON null.</param>
/// <param name="Success">Whether the call worked; false, which no success status goes with, is not trusted.</param>
internal sealed record CloudflareResultWire<T>(
    [property: JsonPropertyName("result")] T? Result,
    [property: JsonPropertyName("success")] bool? Success = null)
    where T : class;
