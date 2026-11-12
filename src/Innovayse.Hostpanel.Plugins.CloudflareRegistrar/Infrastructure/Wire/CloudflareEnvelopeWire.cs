using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The envelope every answer of Cloudflare's API is wrapped in, read without its result: the flag that says whether the
/// call worked and the errors of one that did not.
/// </summary>
/// <param name="Success">Whether the call worked; false for a failed one.</param>
/// <param name="Errors">The errors of a failed call; an element can be the JSON null and is then left out.</param>
internal sealed record CloudflareEnvelopeWire(
    [property: JsonPropertyName("success")] bool? Success,
    [property: JsonPropertyName("errors")] IReadOnlyList<CloudflareErrorWire?>? Errors);
