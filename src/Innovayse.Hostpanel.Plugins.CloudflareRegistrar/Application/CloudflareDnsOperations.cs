using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The DNS operations of a domain whose zone Cloudflare hosts. The records live in the zone API, not in the Registrar
/// API, so each operation first finds the zone of the domain. Cloudflare gives every record an identifier, but the host
/// keeps none, so a change reads the records of the type and name it touches (the documented filters of the list),
/// finds the record by type, name and value, and acts on the identifier Cloudflare gave it; a repeat then finds the
/// work done. The zone API has no sandbox, so in test mode every operation is not supported and nothing is sent.
/// </summary>
internal sealed class CloudflareDnsOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly CloudflareDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="CloudflareDnsOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    public CloudflareDnsOperations(ICloudflareApi api, CloudflareDomainLoader loader)
    {
        _api = api;
        _loader = loader;
    }

    /// <summary>Reads the records of the zone that the plugin can represent.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, <c>NotFound</c> for a domain without a zone, <c>NotSupported</c> or a refusal.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ValueFailure<IReadOnlyList<RegistrarDnsRecord>>(zoneRefusal);
        }

        var records = await _api.GetRecordsAsync(zone.Connection, zone.Value, null, ct);
        return records.Refusal is { } refusal
            ? CloudflareOutcomes.ValueFailure<IReadOnlyList<RegistrarDnsRecord>>(refusal)
            : ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(records.Value);
    }

    /// <summary>Adds a record, unless the zone already holds it.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c>, <c>NotSupported</c> or a refusal.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        if (!CloudflareDnsRecords.IsAcceptable(context.Record))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ActionFailure(zoneRefusal);
        }

        var set = await _api.GetRecordsAsync(zone.Connection, zone.Value, context.Record, ct);
        if (set.Refusal is { } setRefusal)
        {
            return CloudflareOutcomes.ActionFailure(setRefusal);
        }

        if (set.Value.Any(held => CloudflareDnsRecords.Same(held, context.Record)))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return Answer(await _api.AddRecordAsync(zone.Connection, zone.Value, context.Record, ct));
    }

    /// <summary>Changes a record, unless the zone already shows the change.</summary>
    /// <param name="context">The account, the domain, the record as it is now and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, <c>AlreadyApplied</c>, <c>NotFound</c>, <c>NotSupported</c> or a refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or a record it returned has no identifier.
    /// </exception>
    public async Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        if (!CloudflareDnsRecords.IsFindable(context.Current) || !CloudflareDnsRecords.IsAcceptable(context.Updated))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ActionFailure(zoneRefusal);
        }

        var current = await _api.GetRecordsAsync(zone.Connection, zone.Value, context.Current, ct);
        if (current.Refusal is { } currentRefusal)
        {
            return CloudflareOutcomes.ActionFailure(currentRefusal);
        }

        var held = current.Value.FirstOrDefault(record => CloudflareDnsRecords.Same(record, context.Current));
        if (held is null)
        {
            // The record is gone. When it already has the updated content an earlier attempt did the work.
            return await HasUpdatedAsync(zone, context, current.Value, ct);
        }

        if (CloudflareDnsRecords.Satisfies(held, context.Updated))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.UpdateRecordAsync(zone.Connection, zone.Value, IdOf(held), context.Updated, ct);
        return Answer(reply);
    }

    /// <summary>Removes a record, unless it is already gone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a record that is gone, <c>NotFound</c>, <c>NotSupported</c> or a
    /// refusal.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or a record it returned has no identifier.
    /// </exception>
    public async Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        if (!CloudflareDnsRecords.IsFindable(context.Record))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        var zone = await _loader.LoadZoneAsync(context.Connection, context.Domain, ct);
        if (zone.Refusal is { } zoneRefusal)
        {
            return CloudflareOutcomes.ActionFailure(zoneRefusal);
        }

        var set = await _api.GetRecordsAsync(zone.Connection, zone.Value, context.Record, ct);
        if (set.Refusal is { } setRefusal)
        {
            return CloudflareOutcomes.ActionFailure(setRefusal);
        }

        var held = set.Value.FirstOrDefault(record => CloudflareDnsRecords.Same(record, context.Record));
        if (held is null)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return Answer(await _api.DeleteRecordAsync(zone.Connection, zone.Value, IdOf(held), ct));
    }

    /// <summary>Tells whether a record that is gone already has the updated content.</summary>
    /// <param name="zone">The zone.</param>
    /// <param name="context">The update.</param>
    /// <param name="currentSet">The records of the type and name of the current record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> when the zone holds the updated record, otherwise <c>NotFound</c>, or a refusal.
    /// </returns>
    private async Task<OperationResult<RegistrarRefusalReason>> HasUpdatedAsync(
        CloudflareLoaded<CloudflareZone> zone,
        RegistrarDnsRecordUpdateContext context,
        IReadOnlyList<RegistrarDnsRecord> currentSet,
        CancellationToken ct)
    {
        var updatedSet = currentSet;
        if (!CloudflareDnsRecords.InSameSet(context.Current, context.Updated))
        {
            var reply = await _api.GetRecordsAsync(zone.Connection, zone.Value, context.Updated, ct);
            if (reply.Refusal is { } refusal)
            {
                return CloudflareOutcomes.ActionFailure(refusal);
            }

            updatedSet = reply.Value;
        }

        return updatedSet.Any(record => CloudflareDnsRecords.Satisfies(record, context.Updated))
            ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
            : OperationResult<RegistrarRefusalReason>.NotFound();
    }

    /// <summary>Gets the identifier Cloudflare gave a record it returned.</summary>
    /// <param name="record">The record, read from the zone.</param>
    /// <returns>The identifier.</returns>
    /// <exception cref="CloudflareUnavailableException">The record has no identifier.</exception>
    private static string IdOf(RegistrarDnsRecord record)
    {
        return record.Id
            ?? throw new CloudflareUnavailableException(
                CloudflareOperations.GetRecords,
                CloudflareFailureKind.Unexpected,
                detail: "a record has no identifier");
    }

    /// <summary>Answers a change from the reply of Cloudflare.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns><c>Succeeded</c> or the refusal.</returns>
    private static OperationResult<RegistrarRefusalReason> Answer(CloudflareReply reply)
    {
        return reply.Refusal is { } refusal
            ? CloudflareOutcomes.ActionFailure(refusal)
            : OperationResult<RegistrarRefusalReason>.Done();
    }
}
