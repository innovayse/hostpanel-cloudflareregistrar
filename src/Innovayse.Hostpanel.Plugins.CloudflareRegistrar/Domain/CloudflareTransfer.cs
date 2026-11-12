using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>An incoming transfer, checked and ready to be sent.</summary>
/// <param name="Domain">The domain.</param>
/// <param name="AuthCode">
/// The authorization code of the losing registrar, or null for a name whose extension has none. Secret: the record
/// prints it masked.
/// </param>
/// <param name="Privacy">Whether WHOIS redaction is wanted once the transfer is complete.</param>
/// <param name="Contact">The registrant. Personal data: the record prints it masked.</param>
internal sealed record CloudflareTransfer(
    CloudflareDomainName Domain,
    string? AuthCode,
    bool Privacy,
    RegistrarContact Contact)
{
    /// <summary>Prints the record without its authorization code, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Domain = ").Append(Domain);
        builder.Append(", AuthCode = ").Append(SecretMask.Text);
        builder.Append(", Privacy = ").Append(Privacy);
        builder.Append(", Contact = ").Append(Contact);
        return true;
    }
}
