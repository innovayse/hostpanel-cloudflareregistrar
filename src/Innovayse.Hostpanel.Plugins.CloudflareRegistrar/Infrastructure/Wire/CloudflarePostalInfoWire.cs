using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The name and the address of a contact, in Cloudflare's JSON.</summary>
/// <param name="Name">The complete name in one string. Personal data.</param>
/// <param name="Organization">The organization, or null for none. Personal data.</param>
/// <param name="Address">The postal address. Personal data.</param>
internal sealed record CloudflarePostalInfoWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("organization"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Organization,
    [property: JsonPropertyName("address")] CloudflareAddressWire Address)
{
    /// <summary>Prints the record without its members, which are personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(CloudflareMask.Text);
        builder.Append(", Organization = ").Append(Organization is null ? "null" : CloudflareMask.Text);
        builder.Append(", Address = ").Append(CloudflareMask.Text);
        return true;
    }
}
