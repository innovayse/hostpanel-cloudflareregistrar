using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>What Cloudflare holds for the DNSSEC of one zone.</summary>
/// <param name="Status">Where DNSSEC stands.</param>
/// <param name="Records">
/// The delegation signer record Cloudflare publishes while DNSSEC is active, and no record in any other status.
/// </param>
internal sealed record CloudflareDnssec(CloudflareDnssecStatus Status, IReadOnlyList<RegistrarDsRecord> Records)
{
    /// <summary>Gets a value that says whether DNSSEC is off or being switched off.</summary>
    public bool IsOff => Status is CloudflareDnssecStatus.Disabled or CloudflareDnssecStatus.PendingDisabled;

    /// <summary>Tells whether a wanted list of records is the one Cloudflare publishes now.</summary>
    /// <param name="wanted">The records the host asks for.</param>
    /// <returns>
    /// True when both lists hold the same records, whatever their order and the case of the digest; a record is the
    /// same when its key tag, algorithm, digest type and digest agree.
    /// </returns>
    public bool Publishes(IReadOnlyList<RegistrarDsRecord> wanted)
    {
        return wanted.Count == Records.Count && wanted.All(record => Records.Any(held => Same(held, record)));
    }

    /// <summary>Tells whether two delegation signer records are the same.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <returns>True when the key tag, algorithm, digest type and digest agree; the digest ignores case.</returns>
    private static bool Same(RegistrarDsRecord first, RegistrarDsRecord second)
    {
        return first.KeyTag == second.KeyTag
            && first.Algorithm == second.Algorithm
            && first.DigestType == second.DigestType
            && string.Equals(first.Digest, second.Digest, StringComparison.OrdinalIgnoreCase);
    }
}
