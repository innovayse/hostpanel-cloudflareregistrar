using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>A contact, in Cloudflare's JSON.</summary>
/// <param name="Email">The e-mail address. Personal data.</param>
/// <param name="Phone">The phone number as <c>+{country code}.{number}</c>. Personal data.</param>
/// <param name="PostalInfo">The name and the address. Personal data.</param>
internal sealed record CloudflareContactWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("phone")] string Phone,
    [property: JsonPropertyName("postal_info")] CloudflarePostalInfoWire PostalInfo)
{
    /// <summary>Prints the record without its members, which are personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(CloudflareMask.Text);
        builder.Append(", Phone = ").Append(CloudflareMask.Text);
        builder.Append(", PostalInfo = ").Append(CloudflareMask.Text);
        return true;
    }
}
