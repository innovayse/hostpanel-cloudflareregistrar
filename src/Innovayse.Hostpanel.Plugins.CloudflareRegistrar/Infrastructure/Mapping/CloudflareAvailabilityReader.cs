using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the answer of a domain check into the plugin's type. The answer must hold an entry for the name that was
/// asked about, and the entry must say whether the name is registrable and why not or at which tier, in the documented
/// words; an answer that does not is not guessed at, it throws.
/// </summary>
internal static class CloudflareAvailabilityReader
{
    /// <summary>Reads the answer of a check.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="domain">The domain that was asked about.</param>
    /// <param name="wire">The result as Cloudflare wrote it.</param>
    /// <returns>
    /// What the check says about the name. A registrable name at a premium price is not registrable through the API.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The answer holds no entry for the name, or the entry lacks a member or holds a word that is not documented.
    /// </exception>
    public static CloudflareAvailability Read(
        string operation,
        CloudflareDomainName domain,
        CloudflareDomainCheckWire wire)
    {
        var entry = (wire.Domains ?? [])
            .OfType<CloudflareCheckedDomainWire>()
            .FirstOrDefault(candidate => CloudflareDomainName.TryParse(candidate.Name) == domain)
            ?? throw Unexpected(operation, "the answer holds no entry for the name");
        var registrable = entry.Registrable
            ?? throw Unexpected(operation, "the entry does not say whether the name is registrable");
        if (!registrable)
        {
            return new CloudflareAvailability(
                CloudflareWords.ReasonOf(entry.Reason)
                ?? throw Unexpected(operation, "the entry has a reason that is not documented"));
        }

        return entry.Tier switch
        {
            CloudflareWords.StandardTier => new CloudflareAvailability(null),
            CloudflareWords.PremiumTier => new CloudflareAvailability(CloudflareUnavailableReason.DomainPremium),
            _ => throw Unexpected(operation, "the entry has a tier that is not documented"),
        };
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
