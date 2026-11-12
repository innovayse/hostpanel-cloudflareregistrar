using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>One domain of a transfer check, in Cloudflare's JSON.</summary>
/// <param name="DomainName">The domain name.</param>
/// <param name="AuthCode">
/// The authorization code, base64 encoded as the documentation asks, or null for an extension without one, which
/// leaves the member out. Secret.
/// </param>
internal sealed record CloudflareTransferCheckDomainWire(
    [property: JsonPropertyName("domain_name")] string DomainName,
    [property: JsonPropertyName("auth_code"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? AuthCode)
{
    /// <summary>Prints the record without its code, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("DomainName = ").Append(DomainName);
        builder.Append(", AuthCode = ").Append(CloudflareMask.Text);
        return true;
    }
}
