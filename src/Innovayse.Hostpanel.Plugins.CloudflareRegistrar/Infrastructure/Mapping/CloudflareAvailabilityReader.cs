using Hostpanel.Sdk.Plugins.Registrar;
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
    /// What the check says about the name. A registrable name at a premium price is not registrable through the API,
    /// and carries its price when Cloudflare gave it.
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
            ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer holds no entry for the name");
        var registrable = entry.Registrable
            ?? throw CloudflareUnavailableException.Unexpected(
                operation,
                "the entry does not say whether the name is registrable");
        if (!registrable)
        {
            return new CloudflareAvailability(
                CloudflareWords.ReasonOf(entry.Reason)
                ?? throw CloudflareUnavailableException.Unexpected(
                    operation,
                    "the entry has a reason that is not documented"));
        }

        return ReadTier(operation, entry);
    }

    /// <summary>Reads the tier of an entry that says the name is registrable.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="entry">The entry as Cloudflare wrote it.</param>
    /// <returns>
    /// Registrable for the standard tier; the premium reason, with the price when the entry has a readable one, for the
    /// premium tier.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">The entry holds a tier that is not documented.</exception>
    public static CloudflareAvailability ReadTier(string operation, CloudflareCheckedDomainWire entry)
    {
        return entry.Tier switch
        {
            CloudflareWords.StandardTier => new CloudflareAvailability(null),
            CloudflareWords.PremiumTier => new CloudflareAvailability(
                CloudflareUnavailableReason.DomainPremium,
                PriceOf(entry.Pricing)),
            _ => throw CloudflareUnavailableException.Unexpected(
                operation,
                "the entry has a tier that is not documented"),
        };
    }

    /// <summary>
    /// Reads the prices of a name. The price is an extra on the answer, so prices that cannot be read leave the answer
    /// without a price instead of discarding what the check says about the name.
    /// </summary>
    /// <param name="pricing">The prices as Cloudflare wrote them, or null when it gave none.</param>
    /// <returns>The price, or null when Cloudflare gave none or gave prices that are not readable.</returns>
    private static RegistrarPremiumPrice? PriceOf(CloudflarePricingWire? pricing)
    {
        return pricing is null
            ? null
            : CloudflarePricing.TryRead(pricing.Currency, pricing.RegistrationCost, pricing.RenewalCost);
    }
}
