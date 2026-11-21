using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the DNSSEC Cloudflare returned for a zone into the plugin's type. The status must be one of the documented
/// words, and while DNSSEC is active the delegation signer values must all be there; an answer that is not is not
/// guessed at, it throws.
/// </summary>
internal static class CloudflareDnssecReader
{
    /// <summary>Reads the DNSSEC of a zone.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="wire">The DNSSEC as Cloudflare wrote it.</param>
    /// <returns>
    /// The status, and the delegation signer record while DNSSEC is active; in any other status there is no record to
    /// publish.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The status is not documented, or an active DNSSEC lacks a value or holds a number that is not one.
    /// </exception>
    public static CloudflareDnssec Read(string operation, CloudflareDnssecWire wire)
    {
        var status = CloudflareWords.DnssecStatusOf(wire.Status)
            ?? throw CloudflareUnavailableException.Unexpected(
                operation,
                "the DNSSEC has a status that is not documented");
        if (status != CloudflareDnssecStatus.Active)
        {
            return new CloudflareDnssec(status, []);
        }

        if (wire.KeyTag is not { } keyTag || wire.Digest is null
            || !int.TryParse(wire.Algorithm, NumberStyles.None, CultureInfo.InvariantCulture, out var algorithm)
            || !int.TryParse(wire.DigestType, NumberStyles.None, CultureInfo.InvariantCulture, out var digestType))
        {
            throw CloudflareUnavailableException.Unexpected(operation, "an active DNSSEC lacks its delegation values");
        }

        return new CloudflareDnssec(status, [new RegistrarDsRecord(keyTag, algorithm, digestType, wire.Digest)]);
    }
}
