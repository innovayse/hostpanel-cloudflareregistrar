using System.Net;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>
/// Cloudflare's Registrar and zone APIs over the host's transport. It builds each call from the plugin's own types,
/// sends it through <see cref="CloudflareHttp"/> and turns the answer into a reply: a refusal Cloudflare gives is a
/// refusal in the reply, and an answer the plugin cannot trust throws.
/// </summary>
/// <remarks>
/// A registration, a transfer and a change count only when Cloudflare answers with the status the documentation gives
/// for the call and with the member that proves the work was accepted. Logs carry the operation name and the HTTP
/// status only: the request address, the message of the error and the body can echo a domain or a contact.
/// </remarks>
internal sealed class CloudflareApiClient : ICloudflareApi
{
    /// <summary>The status of a read that worked.</summary>
    private static readonly HttpStatusCode[] OnlyOk = [HttpStatusCode.OK];

    /// <summary>Sends the calls.</summary>
    private readonly CloudflareHttp _http;

    /// <summary>Where a refusal is recorded.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CloudflareApiClient"/> class.</summary>
    /// <param name="http">Sends the calls.</param>
    /// <param name="logger">Where a refusal is recorded.</param>
    public CloudflareApiClient(CloudflareHttp http, ILogger logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareDomainInfo>> GetRegistrationAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.GetRegistration,
            HttpMethod.Get,
            CloudflarePaths.Registration(connection, domain),
            NotFoundIsAbsence: true);
        return QueryAsync(
            connection,
            call,
            body => CloudflareDomainReader.Read(
                call.Operation,
                domain,
                ResultOf<CloudflareRegistrationWire>(call.Operation, body)),
            ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareAvailability>> CheckAvailabilityAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.CheckAvailability,
            HttpMethod.Post,
            CloudflarePaths.Check(connection),
            CloudflareJson.Write(new CloudflareDomainCheckRequestWire([domain.Name])));
        return QueryAsync(
            connection,
            call,
            body => CloudflareAvailabilityReader.Read(
                call.Operation,
                domain,
                ResultOf<CloudflareDomainCheckWire>(call.Operation, body)),
            ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareTransferCheck>> CheckTransferAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        string authCode,
        CancellationToken ct)
    {
        var request = new CloudflareTransferCheckRequestWire(
            [new CloudflareTransferCheckDomainWire(domain.Name, CloudflareBodyMapper.EncodedCode(authCode))]);
        var call = new CloudflareCall(
            CloudflareOperations.CheckTransfer,
            HttpMethod.Post,
            CloudflarePaths.TransferEligibility(connection),
            CloudflareJson.Write(request));
        return QueryAsync(
            connection,
            call,
            body => CloudflareTransferCheckReader.Read(
                call.Operation,
                domain,
                ResultOf<CloudflareTransferCheckWire>(call.Operation, body)),
            ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareWorkflow>> RegisterAsync(
        CloudflareConnection connection,
        CloudflareRegistration registration,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.Register,
            HttpMethod.Post,
            CloudflarePaths.RegistrationList(connection),
            CloudflareJson.Write(CloudflareBodyMapper.Registration(registration)));
        return WorkflowAsync(connection, call, [HttpStatusCode.Created, HttpStatusCode.Accepted], ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareWorkflow>> TransferInAsync(
        CloudflareConnection connection,
        CloudflareTransfer transfer,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.TransferIn,
            HttpMethod.Post,
            CloudflarePaths.Transfer(connection, transfer.Domain),
            CloudflareJson.Write(CloudflareBodyMapper.Transfer(transfer)));
        return WorkflowAsync(connection, call, [HttpStatusCode.Accepted], ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareWorkflow>> SetAutoRenewAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        bool enabled,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.SetAutoRenew,
            HttpMethod.Patch,
            CloudflarePaths.Registration(connection, domain),
            CloudflareJson.Write(new CloudflareAutoRenewWire(enabled)));
        return WorkflowAsync(connection, call, [HttpStatusCode.OK, HttpStatusCode.Accepted], ct);
    }

    /// <inheritdoc/>
    public async Task<CloudflareReply> ListRegistrationsAsync(CloudflareConnection connection, CancellationToken ct)
    {
        var path = CloudflarePaths.WithQuery(
            CloudflarePaths.RegistrationList(connection),
            (CloudflareQueryKeys.PerPage, CloudflarePaths.Number(CloudflareLimits.ProbePageSize)));
        var call = new CloudflareCall(CloudflareOperations.ListRegistrations, HttpMethod.Get, path);
        var reply = await _http.SendAsync(connection, call, ct);
        if (!reply.IsSuccess)
        {
            return CloudflareReply.Refused(RefusalOf(call, reply));
        }

        RequireDocumented(call, reply, OnlyOk);
        CloudflareJson.Read<CloudflarePageWire<CloudflareRegistrationWire>>(call.Operation, reply.Body);
        return CloudflareReply.Accepted;
    }

    /// <inheritdoc/>
    public Task<CloudflareReply<CloudflareZone>> GetZoneAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct)
    {
        var path = CloudflarePaths.WithQuery(
            CloudflarePaths.ZoneList(),
            (CloudflareQueryKeys.Name, domain.Name),
            (CloudflareQueryKeys.AccountId, connection.AccountId));
        var call = new CloudflareCall(CloudflareOperations.GetZone, HttpMethod.Get, path);
        return QueryAsync(connection, call, body => ReadZone(call.Operation, domain, body), ct);
    }

    /// <inheritdoc/>
    public async Task<CloudflareReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordsAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        RegistrarDnsRecord? like,
        CancellationToken ct)
    {
        var records = new List<RegistrarDnsRecord>();
        for (var number = 1; number <= CloudflareLimits.MaxRecordPages; number++)
        {
            var call = new CloudflareCall(
                CloudflareOperations.GetRecords,
                HttpMethod.Get,
                CloudflarePaths.WithQuery(CloudflarePaths.Records(zone), RecordQuery(zone, like, number)));
            var reply = await _http.SendAsync(connection, call, ct);
            if (!reply.IsSuccess)
            {
                return CloudflareReply<IReadOnlyList<RegistrarDnsRecord>>.Refused(RefusalOf(call, reply));
            }

            RequireDocumented(call, reply, OnlyOk);
            var page = CloudflareJson.Read<CloudflarePageWire<CloudflareRecordWire>>(call.Operation, reply.Body);
            records.AddRange(ReadRecords(call.Operation, zone, page));
            var total = page.ResultInfo?.TotalPages
                ?? throw Unexpected(call.Operation, "the page does not say how many pages there are");
            if (number >= total)
            {
                return CloudflareReply<IReadOnlyList<RegistrarDnsRecord>>.Answered(records);
            }
        }

        throw new CloudflareUnavailableException(
            CloudflareOperations.GetRecords,
            CloudflareFailureKind.TooLarge,
            detail: "the zone has more pages of records than the plugin reads");
    }

    /// <inheritdoc/>
    public Task<CloudflareReply> AddRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        RegistrarDnsRecord record,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.AddRecord,
            HttpMethod.Post,
            CloudflarePaths.Records(zone),
            CloudflareJson.Write(CloudflareRecordMapper.ToBody(zone, record)));
        return RecordChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply> UpdateRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        string recordId,
        RegistrarDnsRecord record,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.UpdateRecord,
            HttpMethod.Patch,
            CloudflarePaths.Record(zone, recordId),
            CloudflareJson.Write(CloudflareRecordMapper.ToBody(zone, record)));
        return RecordChangeAsync(connection, call, ct);
    }

    /// <inheritdoc/>
    public Task<CloudflareReply> DeleteRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        string recordId,
        CancellationToken ct)
    {
        var call = new CloudflareCall(
            CloudflareOperations.DeleteRecord,
            HttpMethod.Delete,
            CloudflarePaths.Record(zone, recordId));
        return RecordChangeAsync(connection, call, ct);
    }

    /// <summary>Builds the query parameters of one page of the records of a zone.</summary>
    /// <param name="zone">The zone.</param>
    /// <param name="like">A record that narrows the read to its type and name, or null.</param>
    /// <param name="number">The number of the page, counted from one.</param>
    /// <returns>The parameters, in order.</returns>
    private static (string Key, string Value)[] RecordQuery(CloudflareZone zone, RegistrarDnsRecord? like, int number)
    {
        var parameters = new List<(string Key, string Value)>();
        if (like is not null)
        {
            parameters.Add((CloudflareQueryKeys.Type, CloudflareRecordMapper.WordOf(like.Type)));
            parameters.Add((CloudflareQueryKeys.Name, CloudflareHostName.Qualify(like.Host, zone.Name.Name)));
        }

        parameters.Add((CloudflareQueryKeys.Page, CloudflarePaths.Number(number)));
        parameters.Add((CloudflareQueryKeys.PerPage, CloudflarePaths.Number(CloudflareLimits.RecordsPerPage)));
        return [.. parameters];
    }

    /// <summary>Reads the records of one page.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="page">The page as Cloudflare wrote it.</param>
    /// <returns>The records of a type the plugin can represent.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The page holds no result, or one of its elements is the JSON null, or a record is not in the documented shape.
    /// </exception>
    private static IEnumerable<RegistrarDnsRecord> ReadRecords(
        string operation,
        CloudflareZone zone,
        CloudflarePageWire<CloudflareRecordWire> page)
    {
        var elements = page.Result ?? throw Unexpected(operation, "the answer holds no result");
        return elements
            .Select(element => element ?? throw Unexpected(operation, "the answer has an empty element"))
            .Select(element => CloudflareRecordMapper.FromWire(operation, zone, element))
            .OfType<RegistrarDnsRecord>();
    }

    /// <summary>Reads the answer to a search for the zone of a domain.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The zone, or the refusal when the account has none for the domain.</returns>
    /// <exception cref="CloudflareUnavailableException">The body is not what the documentation describes.</exception>
    private static CloudflareZone? ReadZone(string operation, CloudflareDomainName domain, string body)
    {
        var page = CloudflareJson.Read<CloudflarePageWire<CloudflareZoneWire>>(operation, body);
        return CloudflareZoneReader.Read(operation, domain, page);
    }

    /// <summary>Reads the result of an answer.</summary>
    /// <typeparam name="T">The wire type of the result.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The result.</returns>
    /// <exception cref="CloudflareUnavailableException">The body holds no result of that shape.</exception>
    private static T ResultOf<T>(string operation, string body)
        where T : class
    {
        return CloudflareJson.Read<CloudflareResultWire<T>>(operation, body).Result
            ?? throw Unexpected(operation, "the answer holds no result");
    }

    /// <summary>Builds the exception for an answer that is not what the documentation describes.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="detail">A fixed phrase that says what was wrong.</param>
    /// <returns>The exception.</returns>
    private static CloudflareUnavailableException Unexpected(string operation, string detail)
    {
        return new CloudflareUnavailableException(operation, CloudflareFailureKind.Unexpected, detail: detail);
    }

    /// <summary>Refuses a successful answer whose status the documentation does not give for the call.</summary>
    /// <param name="call">The call.</param>
    /// <param name="reply">The answer, a success.</param>
    /// <param name="documented">The statuses the documentation gives for the call.</param>
    /// <exception cref="CloudflareUnavailableException">The status is not one of the documented ones.</exception>
    private static void RequireDocumented(
        CloudflareCall call,
        CloudflareHttpReply reply,
        HttpStatusCode[] documented)
    {
        if (!documented.Contains(reply.Status))
        {
            throw new CloudflareUnavailableException(
                call.Operation,
                CloudflareFailureKind.Unexpected,
                (int)reply.Status,
                "the status is not one the API documents for the call");
        }
    }

    /// <summary>Runs a call that reads something.</summary>
    /// <typeparam name="T">What the call reads.</typeparam>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="read">
    /// Reads the value out of the body of a successful answer; null stands for an answer that holds nothing, which is
    /// a not found refusal.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The value, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or the refusal is not one the plugin can act on.
    /// </exception>
    private async Task<CloudflareReply<T>> QueryAsync<T>(
        CloudflareConnection connection,
        CloudflareCall call,
        Func<string, T?> read,
        CancellationToken ct)
        where T : class
    {
        var reply = await _http.SendAsync(connection, call, ct);
        if (!reply.IsSuccess)
        {
            return CloudflareReply<T>.Refused(RefusalOf(call, reply));
        }

        RequireDocumented(call, reply, OnlyOk);
        return read(reply.Body) is { } value
            ? CloudflareReply<T>.Answered(value)
            : CloudflareReply<T>.Refused(CloudflareRefusal.NotFound);
    }

    /// <summary>Runs a call that starts a registration, a transfer or an update, each a workflow.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="documented">The statuses the documentation gives for the call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the workflow stands, or the refusal. A refusal means nothing was changed or bought.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or the refusal is not one the plugin can act on: whether money was
    /// spent is not known.
    /// </exception>
    private async Task<CloudflareReply<CloudflareWorkflow>> WorkflowAsync(
        CloudflareConnection connection,
        CloudflareCall call,
        HttpStatusCode[] documented,
        CancellationToken ct)
    {
        var reply = await _http.SendAsync(connection, call, ct);
        if (!reply.IsSuccess)
        {
            return CloudflareReply<CloudflareWorkflow>.Refused(RefusalOf(call, reply));
        }

        RequireDocumented(call, reply, documented);
        var workflow = CloudflareWorkflowReader.Read(
            call.Operation,
            ResultOf<CloudflareWorkflowWire>(call.Operation, reply.Body));
        return CloudflareReply<CloudflareWorkflow>.Answered(workflow);
    }

    /// <summary>Runs a call that changes a record; it counts only when Cloudflare answers with the record.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, the success holds no record, or the refusal is not one the plugin can
    /// act on.
    /// </exception>
    private async Task<CloudflareReply> RecordChangeAsync(
        CloudflareConnection connection,
        CloudflareCall call,
        CancellationToken ct)
    {
        var reply = await _http.SendAsync(connection, call, ct);
        if (!reply.IsSuccess)
        {
            return CloudflareReply.Refused(RefusalOf(call, reply));
        }

        RequireDocumented(call, reply, OnlyOk);
        ResultOf<CloudflareRecordWire>(call.Operation, reply.Body);
        return CloudflareReply.Accepted;
    }

    /// <summary>Decides why Cloudflare refused a call, and records the refusal.</summary>
    /// <param name="call">The call.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">The refusal is not one the plugin can act on.</exception>
    private CloudflareRefusal RefusalOf(CloudflareCall call, CloudflareHttpReply reply)
    {
        var refusal = CloudflareFailures.Classify(reply.Status, call.NotFoundIsAbsence)
            ?? throw new CloudflareUnavailableException(
                call.Operation,
                CloudflareFailureKind.Unexpected,
                (int)reply.Status,
                "the refusal is not one the plugin can act on");
        if (refusal != CloudflareRefusal.NotFound)
        {
            _logger.LogWarning(
                "Cloudflare refused {Operation} with HTTP {Status}.",
                call.Operation,
                (int)reply.Status);
        }

        return refusal;
    }
}
