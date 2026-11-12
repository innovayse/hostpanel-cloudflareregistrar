using System.Text;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>The one place that turns a registration or a transfer into the body Cloudflare wants.</summary>
internal static class CloudflareBodyMapper
{
    /// <summary>Builds the body of a registration.</summary>
    /// <param name="registration">The registration. Its contact is personal data.</param>
    /// <returns>The body.</returns>
    public static CloudflareRegisterWire Registration(CloudflareRegistration registration)
    {
        return new CloudflareRegisterWire(
            registration.Domain.Name,
            registration.Years,
            registration.AutoRenew,
            PrivacyWord(registration.Privacy),
            CloudflareContactMapper.ToWire(registration.Contact));
    }

    /// <summary>Builds the body of an incoming transfer.</summary>
    /// <param name="transfer">The transfer. Its code is secret and its contact is personal data.</param>
    /// <returns>
    /// The body, with the authorization code, when the extension has one, base64 encoded as the documentation asks.
    /// </returns>
    public static CloudflareTransferWire Transfer(CloudflareTransfer transfer)
    {
        return new CloudflareTransferWire(
            EncodedCode(transfer.AuthCode),
            PrivacyWord(transfer.Privacy),
            CloudflareContactMapper.ToWire(transfer.Contact));
    }

    /// <summary>Encodes an authorization code the way the documentation asks.</summary>
    /// <param name="authCode">The code, which is secret, or null for a name whose extension has none.</param>
    /// <returns>
    /// The code in base64 (RFC 4648, standard alphabet, no line breaks), or null, which leaves the member out of the
    /// body.
    /// </returns>
    public static string? EncodedCode(string? authCode)
    {
        return authCode is null ? null : Convert.ToBase64String(Encoding.UTF8.GetBytes(authCode));
    }

    /// <summary>Gets the privacy mode word that asks for WHOIS redaction or for none.</summary>
    /// <param name="redaction">Whether redaction is wanted.</param>
    /// <returns>The word.</returns>
    private static string PrivacyWord(bool redaction)
    {
        return CloudflareWords.WordOf(redaction ? CloudflarePrivacyMode.Redaction : CloudflarePrivacyMode.Off);
    }
}
