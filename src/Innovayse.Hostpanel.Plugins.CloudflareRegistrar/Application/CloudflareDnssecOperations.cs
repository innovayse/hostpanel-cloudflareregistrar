using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The DNSSEC of a domain whose zone Cloudflare hosts. Cloudflare makes the signing key and publishes the delegation
/// signer record itself, so the plugin reads that record and switches DNSSEC off, and never turns it on or accepts a
/// record the host made: a list other than the empty one and the one Cloudflare publishes is not supported. The zone
/// API has no sandbox, so in test mode both operations are not supported and nothing is sent.
/// </summary>
internal sealed class CloudflareDnssecOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly CloudflareDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="CloudflareDnssecOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    public CloudflareDnssecOperations(ICloudflareApi api, CloudflareDomainLoader loader)
    {
        _api = api;
        _loader = loader;
    }

    /// <summary>Reads the delegation signer records of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The record Cloudflare publishes while DNSSEC is active, none in any other status, <c>NotFound</c> for a domain
    /// without a zone, <c>NotSupported</c> in test mode, or a refusal.
    /// </returns>
    /// <exception cref="Domain.CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    public async Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ValueFailure<IReadOnlyList<RegistrarDsRecord>>(zoneRefusal);
        }

        var dnssec = await _api.GetDnssecAsync(zone.Connection, zone.Value, ct);
        return dnssec.Refusal is { } refusal
            ? CloudflareOutcomes.ValueFailure<IReadOnlyList<RegistrarDsRecord>>(refusal)
            : ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Done(dnssec.Value.Records);
    }

    /// <summary>Switches DNSSEC off, or confirms what Cloudflare already publishes.</summary>
    /// <param name="context">The account, the domain and the complete list of records wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// For the empty list: <c>AlreadyApplied</c> when DNSSEC is off or being switched off, otherwise done after
    /// Cloudflare switches it off. For the record Cloudflare publishes now: <c>AlreadyApplied</c>. For any other list:
    /// <c>NotSupported</c>, because Cloudflare chooses the records. <c>NotFound</c> for a domain without a zone,
    /// <c>NotSupported</c> in test mode, or a refusal.
    /// </returns>
    /// <exception cref="Domain.CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    public async Task<OperationResult<RegistrarRefusalReason>> SetDnssecAsync(
        RegistrarDnssecContext context,
        CancellationToken ct)
    {
        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ActionFailure(zoneRefusal);
        }

        var current = await _api.GetDnssecAsync(zone.Connection, zone.Value, ct);
        if (current.Refusal is { } currentRefusal)
        {
            return CloudflareOutcomes.ActionFailure(currentRefusal);
        }

        if (context.Records.Count > 0)
        {
            return current.Value.Publishes(context.Records)
                ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
                : OperationResult<RegistrarRefusalReason>.NotSupported();
        }

        if (current.Value.IsOff)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var disabled = await _api.DisableDnssecAsync(zone.Connection, zone.Value, ct);
        return disabled.Refusal is { } refusal
            ? CloudflareOutcomes.ActionFailure(refusal)
            : OperationResult<RegistrarRefusalReason>.Done();
    }
}
