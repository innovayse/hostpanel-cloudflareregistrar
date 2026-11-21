using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// The calls that change something: the method, the address and the body each one sends, and when a success counts.
/// </summary>
public sealed class CloudflareApiClientChangeTests
{
    /// <summary>The path of the registrations of the account in production, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>The workflow of a registration that succeeded, with the finished registration.</summary>
    private const string SucceededWorkflow =
        "{\"success\":true,\"result\":{\"domain_name\":\"example.com\",\"state\":\"succeeded\",\"completed\":true,"
        + "\"created_at\":\"2026-01-01T00:00:00Z\",\"updated_at\":\"2026-01-01T00:00:03Z\","
        + "\"context\":{\"registration\":{\"domain_name\":\"example.com\",\"status\":\"active\","
        + "\"expires_at\":\"2027-11-12T00:00:00Z\",\"auto_renew\":false,\"privacy_mode\":\"redaction\","
        + "\"locked\":true}},\"links\":{\"self\":\"/accounts/abc/registrar/registrations/example.com\"}}}";

    /// <summary>The workflow of an operation that is still running.</summary>
    private const string RunningWorkflow =
        "{\"success\":true,\"result\":{\"domain_name\":\"example.com\",\"state\":\"in_progress\",\"completed\":false,"
        + "\"links\":{\"self\":\"/x\"}}}";

    /// <summary>The record Cloudflare answers a successful change of a record with.</summary>
    private const string RecordResult =
        "{\"success\":true,\"result\":{\"id\":\"rec0001\",\"type\":\"A\",\"name\":\"www.example.com\","
        + "\"content\":\"192.0.2.1\",\"ttl\":1}}";

    /// <summary>The zone the record calls are made in.</summary>
    private static readonly CloudflareZone Zone = new("zone0001", new CloudflareDomainName("example.com"));

    /// <summary>A registration is posted to the registrations of the account and a finished one is read.</summary>
    [Fact]
    public async Task RegisterAsync_Created_IsPostedAndTheFinishedWorkflowUnderstood()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Created, SucceededWorkflow);
        var registration = new CloudflareRegistration(rig.Domain, 2, true, false, FakeContacts.Host());

        var reply = await rig.Client.RegisterAsync(rig.Connection, registration, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/client/v4/" + Registrations, request.PathAndQuery);
        Assert.Contains("\"domain_name\":\"example.com\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"years\":2", request.Body, StringComparison.Ordinal);
        Assert.Equal(CloudflareWorkflowState.Succeeded, reply.Value.State);
        Assert.Equal(new DateTimeOffset(2027, 11, 12, 0, 0, 0, TimeSpan.Zero), reply.Value.ExpiresAt);
    }

    /// <summary>A registration that is still running is accepted with a 202 and keeps its state.</summary>
    [Fact]
    public async Task RegisterAsync_Accepted_IsStillRunning()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var registration = new CloudflareRegistration(rig.Domain, 1, true, false, FakeContacts.Host());

        var reply = await rig.Client.RegisterAsync(rig.Connection, registration, CancellationToken.None);

        Assert.Equal(CloudflareWorkflowState.InProgress, reply.Value.State);
        Assert.Null(reply.Value.ExpiresAt);
    }

    /// <summary>A 200 is not a status the API documents for a registration, so it does not count as one.</summary>
    [Fact]
    public async Task RegisterAsync_OkStatus_IsNotTrusted()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, SucceededWorkflow);
        var registration = new CloudflareRegistration(rig.Domain, 1, true, false, FakeContacts.Host());

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.RegisterAsync(rig.Connection, registration, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>A registration that answers without a workflow is not a confirmation.</summary>
    [Fact]
    public async Task RegisterAsync_AnswerWithoutAWorkflow_IsNotTrusted()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Created, "{\"success\":true,\"result\":null}");
        var registration = new CloudflareRegistration(rig.Domain, 1, true, false, FakeContacts.Host());

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.RegisterAsync(rig.Connection, registration, CancellationToken.None));
    }

    /// <summary>A transfer is posted to the transfer address of the domain and only a 202 counts.</summary>
    [Fact]
    public async Task TransferInAsync_Accepted_IsPostedToTheTransferAddress()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var transfer = new CloudflareTransfer(rig.Domain, "AUTH-CODE-1234", true, FakeContacts.Host());

        var reply = await rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/client/v4/" + Registrations + "/example.com/transfer-in", request.PathAndQuery);
        Assert.Contains("\"auth_code\":\"QVVUSC1DT0RFLTEyMzQ=\"", request.Body, StringComparison.Ordinal);
        Assert.Equal(CloudflareWorkflowState.InProgress, reply.Value.State);
    }

    /// <summary>A transfer that answers with any other success status is not trusted.</summary>
    [Fact]
    public async Task TransferInAsync_CreatedStatus_IsNotTrusted()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Created, RunningWorkflow);
        var transfer = new CloudflareTransfer(rig.Domain, "AUTH-CODE-1234", true, FakeContacts.Host());

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None));
    }

    /// <summary>The automatic renewal is patched on the registration and nothing else is sent.</summary>
    /// <param name="enabled">The wanted state.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetAutoRenewAsync_Flag_IsPatchedOnTheRegistration(bool enabled)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, SucceededWorkflow);

        var reply = await rig.Client.SetAutoRenewAsync(rig.Connection, rig.Domain, enabled, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/client/v4/" + Registrations + "/example.com", request.PathAndQuery);
        Assert.Equal("{\"auto_renew\":" + (enabled ? "true" : "false") + "}", request.Body);
        Assert.Equal(CloudflareWorkflowState.Succeeded, reply.Value.State);
    }

    /// <summary>An update that is still running answers with a 202, which is documented.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_Accepted_IsStillRunning()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);

        var reply = await rig.Client.SetAutoRenewAsync(rig.Connection, rig.Domain, true, CancellationToken.None);

        Assert.Equal(CloudflareWorkflowState.InProgress, reply.Value.State);
    }

    /// <summary>A record is posted to the records of its zone, with its complete name.</summary>
    [Fact]
    public async Task AddRecordAsync_Record_IsPostedToTheZone()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RecordResult);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null);

        var reply = await rig.Client.AddRecordAsync(rig.Connection, Zone, record, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/client/v4/zones/zone0001/dns_records", request.PathAndQuery);
        Assert.Equal(
            "{\"type\":\"A\",\"name\":\"www.example.com\",\"content\":\"192.0.2.1\",\"ttl\":1}",
            request.Body);
        Assert.Null(reply.Refusal);
    }

    /// <summary>A record is patched at its own address, and the patch carries type, name, value and TTL.</summary>
    [Fact]
    public async Task UpdateRecordAsync_Record_IsPatchedAtItsOwnAddress()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RecordResult);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mail.example.net", 600, 10);

        await rig.Client.UpdateRecordAsync(rig.Connection, Zone, "rec0001", record, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/client/v4/zones/zone0001/dns_records/rec0001", request.PathAndQuery);
        Assert.Equal(
            "{\"type\":\"MX\",\"name\":\"example.com\",\"content\":\"mail.example.net\",\"ttl\":600,\"priority\":10}",
            request.Body);
    }

    /// <summary>A record is deleted at its own address, with no body.</summary>
    [Fact]
    public async Task DeleteRecordAsync_Record_IsDeletedAtItsOwnAddress()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"success\":true,\"result\":{\"id\":\"rec0001\"}}");

        var reply = await rig.Client.DeleteRecordAsync(rig.Connection, Zone, "rec0001", CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal("/client/v4/zones/zone0001/dns_records/rec0001", request.PathAndQuery);
        Assert.Equal(string.Empty, request.Body);
        Assert.Null(reply.Refusal);
    }

    /// <summary>A change of a record counts only when Cloudflare answers with the record.</summary>
    /// <param name="body">The body of the success.</param>
    [Theory]
    [InlineData("{\"success\":true}")]
    [InlineData("{\"success\":true,\"result\":null}")]
    [InlineData("not json")]
    public async Task AddRecordAsync_SuccessWithoutTheRecord_IsNotTrusted(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.AddRecordAsync(rig.Connection, Zone, record, CancellationToken.None));
    }

    /// <summary>
    /// The three calls that start a workflow ask Cloudflare to answer at once; the calls on records do not.
    /// </summary>
    [Fact]
    public async Task WorkflowCalls_AskForAnAsynchronousAnswer_AndRecordCallsDoNot()
    {
        var register = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var transfer = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var renew = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var record = ClientRig.Answering(HttpStatusCode.OK, RecordResult);

        await register.Client.RegisterAsync(
            register.Connection,
            new CloudflareRegistration(register.Domain, 1, true, false, FakeContacts.Host()),
            CancellationToken.None);
        await transfer.Client.TransferInAsync(
            transfer.Connection,
            new CloudflareTransfer(transfer.Domain, "AUTH-CODE-1234", true, FakeContacts.Host()),
            CancellationToken.None);
        await renew.Client.SetAutoRenewAsync(renew.Connection, renew.Domain, true, CancellationToken.None);
        await record.Client.AddRecordAsync(
            record.Connection,
            Zone,
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null),
            CancellationToken.None);

        Assert.Equal("respond-async", register.OnlyRequest().Prefer);
        Assert.Equal("respond-async", transfer.OnlyRequest().Prefer);
        Assert.Equal("respond-async", renew.OnlyRequest().Prefer);
        Assert.Equal(string.Empty, record.OnlyRequest().Prefer);
    }

    /// <summary>A transfer of a name whose extension has no authorization code leaves the member out.</summary>
    [Fact]
    public async Task TransferInAsync_WithoutACode_LeavesTheCodeOut()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Accepted, RunningWorkflow);
        var transfer = new CloudflareTransfer(rig.Domain, null, true, FakeContacts.Host());

        await rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None);

        Assert.DoesNotContain("auth_code", rig.OnlyRequest().Body, StringComparison.Ordinal);
    }

    /// <summary>A removal counts only when the result carries the identifier of the record that was sent.</summary>
    /// <param name="body">The body of the success.</param>
    [Theory]
    [InlineData("{\"success\":true,\"result\":{\"id\":\"rec0002\"}}")]
    [InlineData("{\"success\":true,\"result\":{}}")]
    [InlineData("{\"success\":true,\"result\":{\"id\":\"REC0001\"}}")]
    public async Task DeleteRecordAsync_ResultOfAnotherRecord_IsNotTrusted(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.DeleteRecordAsync(rig.Connection, Zone, "rec0001", CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>A change counts only when the record it returns is the record that was sent.</summary>
    [Fact]
    public async Task UpdateRecordAsync_ResultOfAnotherRecord_IsNotTrusted()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RecordResult);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.UpdateRecordAsync(rig.Connection, Zone, "rec0002", record, CancellationToken.None));
    }

    /// <summary>DNSSEC is switched off with a patch that carries the status and nothing else.</summary>
    [Fact]
    public async Task DisableDnssecAsync_Zone_PatchesTheStatusAndReadsTheStateAfterwards()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "{\"success\":true,\"result\":{\"status\":\"pending-disabled\"}}");

        var reply = await rig.Client.DisableDnssecAsync(rig.Connection, Zone, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/client/v4/zones/zone0001/dnssec", request.PathAndQuery);
        Assert.Equal("{\"status\":\"disabled\"}", request.Body);
        Assert.Equal(CloudflareDnssecStatus.PendingDisabled, reply.Value.Status);
    }

    /// <summary>An answer to the switch off that is not DNSSEC is not trusted.</summary>
    [Fact]
    public async Task DisableDnssecAsync_AnswerWithAnUnknownStatus_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"success\":true,\"result\":{\"status\":\"maybe\"}}");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.DisableDnssecAsync(rig.Connection, Zone, CancellationToken.None));
    }
}
