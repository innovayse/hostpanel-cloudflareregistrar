using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>What a transfer check says about one domain.</summary>
/// <param name="Reasons">Why the domain cannot be transferred in; empty when it can.</param>
internal sealed record CloudflareTransferCheck(IReadOnlyList<CloudflareTransferReason> Reasons)
{
    /// <summary>Gets a value that says whether the domain can be transferred in now.</summary>
    public bool IsTransferable => Reasons.Count == 0;
}
