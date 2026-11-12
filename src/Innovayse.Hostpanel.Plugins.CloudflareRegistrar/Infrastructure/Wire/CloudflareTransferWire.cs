using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body of an incoming transfer, in Cloudflare's JSON.</summary>
/// <param name="AuthCode">
/// The authorization code, base64 encoded as the documentation asks, or null for an extension without one, which
/// leaves the member out. Secret.
/// </param>
/// <param name="PrivacyMode">The privacy mode word to apply when the transfer is complete.</param>
/// <param name="Contacts">The contacts. Personal data.</param>
internal sealed record CloudflareTransferWire(
    [property: JsonPropertyName("auth_code"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? AuthCode,
    [property: JsonPropertyName("privacy_mode")] string PrivacyMode,
    [property: JsonPropertyName("contacts")] CloudflareContactsWire Contacts)
{
    /// <summary>Prints the record without its code and contacts, which are secret and personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("AuthCode = ").Append(CloudflareMask.Text);
        builder.Append(", PrivacyMode = ").Append(PrivacyMode);
        builder.Append(", Contacts = ").Append(CloudflareMask.Text);
        return true;
    }
}
