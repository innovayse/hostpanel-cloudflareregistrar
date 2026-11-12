using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The envelope of an answer that carries a page of a list, in Cloudflare's JSON.</summary>
/// <typeparam name="T">The wire type of one element.</typeparam>
/// <param name="Result">The elements of the page; an element can be the JSON null and is then rejected.</param>
/// <param name="ResultInfo">Where the page stands in the list.</param>
/// <param name="Success">Whether the call worked; false, which no success status goes with, is not trusted.</param>
internal sealed record CloudflarePageWire<T>(
    [property: JsonPropertyName("result")] IReadOnlyList<T?>? Result,
    [property: JsonPropertyName("result_info")] CloudflareResultInfoWire? ResultInfo,
    [property: JsonPropertyName("success")] bool? Success = null)
    where T : class;
