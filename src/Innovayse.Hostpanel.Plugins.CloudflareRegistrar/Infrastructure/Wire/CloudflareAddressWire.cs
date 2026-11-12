using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>A postal address, in Cloudflare's JSON. Every member is required by the documentation.</summary>
/// <param name="Street">The street with the building or suite number. Personal data.</param>
/// <param name="City">The city. Personal data.</param>
/// <param name="State">The state, province or region. Personal data.</param>
/// <param name="PostalCode">The postal code. Personal data.</param>
/// <param name="CountryCode">The two letter country code.</param>
internal sealed record CloudflareAddressWire(
    [property: JsonPropertyName("street")] string Street,
    [property: JsonPropertyName("city")] string City,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("postal_code")] string PostalCode,
    [property: JsonPropertyName("country_code")] string CountryCode)
{
    /// <summary>Prints the record without its personal members.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Street = ").Append(CloudflareMask.Text);
        builder.Append(", City = ").Append(CloudflareMask.Text);
        builder.Append(", State = ").Append(CloudflareMask.Text);
        builder.Append(", PostalCode = ").Append(CloudflareMask.Text);
        builder.Append(", CountryCode = ").Append(CountryCode);
        return true;
    }
}
