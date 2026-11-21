using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the answer of a domain search into the names the plugin can offer: the ones Cloudflare says are registrable
/// at the ordinary price. A premium name is left out, because the API does not register it, and so is a name that is
/// not registrable, whose reason a search does not have to give.
/// </summary>
internal static class CloudflareSuggestionReader
{
    /// <summary>Reads the answer of a search.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="wire">The result as Cloudflare wrote it.</param>
    /// <returns>The names that can be registered through the API, in the order Cloudflare gave them.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The answer holds no list, an entry is the JSON null, lacks a usable name or lacks whether it is registrable, or
    /// a registrable entry holds a tier that is not documented.
    /// </exception>
    public static IReadOnlyList<CloudflareDomainName> Read(string operation, CloudflareDomainCheckWire wire)
    {
        var entries = wire.Domains
            ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer holds no list of names");
        var names = new List<CloudflareDomainName>();
        foreach (var entry in entries)
        {
            var found = entry
                ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer has an empty element");
            var name = CloudflareDomainName.TryParse(found.Name)
                ?? throw CloudflareUnavailableException.Unexpected(operation, "an entry has no usable name");
            var registrable = found.Registrable
                ?? throw CloudflareUnavailableException.Unexpected(
                    operation,
                    "an entry does not say whether the name is registrable");
            if (registrable && CloudflareAvailabilityReader.ReadTier(operation, found).IsRegistrable)
            {
                names.Add(name);
            }
        }

        return names;
    }
}
