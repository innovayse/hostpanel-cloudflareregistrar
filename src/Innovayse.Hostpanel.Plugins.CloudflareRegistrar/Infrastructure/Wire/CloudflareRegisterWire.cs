using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The body of a registration, in Cloudflare's JSON.</summary>
/// <param name="DomainName">The domain name. Cloudflare allows one registration per name.</param>
/// <param name="Years">The term, from 1 to 10 years.</param>
/// <param name="AutoRenew">Whether Cloudflare renews the domain by itself.</param>
/// <param name="PrivacyMode">The privacy mode word.</param>
/// <param name="Contacts">The contacts. Personal data.</param>
internal sealed record CloudflareRegisterWire(
    [property: JsonPropertyName("domain_name")] string DomainName,
    [property: JsonPropertyName("years")] int Years,
    [property: JsonPropertyName("auto_renew")] bool AutoRenew,
    [property: JsonPropertyName("privacy_mode")] string PrivacyMode,
    [property: JsonPropertyName("contacts")] CloudflareContactsWire Contacts)
{
    /// <summary>Prints the record without its contacts, which are personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("DomainName = ").Append(DomainName);
        builder.Append(", Years = ").Append(Years);
        builder.Append(", AutoRenew = ").Append(AutoRenew);
        builder.Append(", PrivacyMode = ").Append(PrivacyMode);
        builder.Append(", Contacts = ").Append(CloudflareMask.Text);
        return true;
    }
}
