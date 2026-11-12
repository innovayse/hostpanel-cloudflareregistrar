using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>Where a page stands in a list, in Cloudflare's JSON.</summary>
/// <param name="Page">The number of the page, counted from one.</param>
/// <param name="TotalPages">The number of pages the whole result has.</param>
internal sealed record CloudflareResultInfoWire(
    [property: JsonPropertyName("page")] int? Page,
    [property: JsonPropertyName("total_pages")] int? TotalPages);
