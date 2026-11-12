using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the registration Cloudflare returned into the plugin's type. Every member the documentation marks as required
/// must be there, and every word must be one of the documented list; an answer that is not is not guessed at, it
/// throws.
/// </summary>
internal static class CloudflareDomainReader
{
    /// <summary>Reads a registration.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="domain">The domain that was asked for.</param>
    /// <param name="wire">The registration as Cloudflare wrote it.</param>
    /// <returns>The registration.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The answer names another domain, lacks a required member, holds a word that is not documented, or lacks the
    /// expiry of a registration that is not pending.
    /// </exception>
    public static CloudflareDomainInfo Read(
        string operation,
        CloudflareDomainName domain,
        CloudflareRegistrationWire wire)
    {
        if (CloudflareDomainName.TryParse(wire.DomainName) != domain)
        {
            throw Unexpected(operation, "the registration is for another domain");
        }

        var status = CloudflareWords.StatusOf(wire.Status)
            ?? throw Unexpected(operation, "the registration has a status that is not documented");
        var privacy = CloudflareWords.PrivacyModeOf(wire.PrivacyMode)
            ?? throw Unexpected(operation, "the registration has a privacy mode that is not documented");
        var autoRenew = wire.AutoRenew
            ?? throw Unexpected(operation, "the registration does not say whether it renews by itself");
        var locked = wire.Locked
            ?? throw Unexpected(operation, "the registration does not say whether it is locked");
        if (wire.ExpiresAt is null && status is not (CloudflareDomainStatus.RegistrationPending
            or CloudflareDomainStatus.TransferPending))
        {
            throw Unexpected(operation, "the registration has no expiry");
        }

        return new CloudflareDomainInfo(
            domain,
            status,
            wire.ExpiresAt,
            autoRenew,
            privacy == CloudflarePrivacyMode.Redaction,
            locked);
    }

    /// <summary>Builds the exception for an answer that is not what the documentation describes.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="detail">A fixed phrase that says what was wrong.</param>
    /// <returns>The exception.</returns>
    private static CloudflareUnavailableException Unexpected(string operation, string detail)
    {
        return new CloudflareUnavailableException(operation, CloudflareFailureKind.Unexpected, detail: detail);
    }
}
