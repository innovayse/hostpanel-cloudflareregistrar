using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>What a domain check says about one name.</summary>
/// <param name="Reason">
/// Why the name cannot be registered through the API, or null when it can. A name that is registrable at a premium
/// price counts as <see cref="CloudflareUnavailableReason.DomainPremium"/>, because the API does not register it.
/// </param>
internal sealed record CloudflareAvailability(CloudflareUnavailableReason? Reason)
{
    /// <summary>Gets a value that says whether the name can be registered through the API now.</summary>
    public bool IsRegistrable => Reason is null;
}
