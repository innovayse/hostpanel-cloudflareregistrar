using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The contacts of a registration or a transfer, in Cloudflare's JSON. Every supported extension needs only the
/// registrant from the caller, and Cloudflare derives the other roles from it when a registry asks for them.
/// </summary>
/// <param name="Registrant">The registrant. Personal data.</param>
internal sealed record CloudflareContactsWire(
    [property: JsonPropertyName("registrant")] CloudflareContactWire Registrant)
{
    /// <summary>Prints the record without its contact, which is personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Registrant = ").Append(CloudflareMask.Text);
        return true;
    }
}
