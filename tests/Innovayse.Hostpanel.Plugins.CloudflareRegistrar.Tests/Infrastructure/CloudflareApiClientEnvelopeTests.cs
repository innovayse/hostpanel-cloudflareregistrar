using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// The envelope of an answer is read: a refusal counts only when the body is the envelope of a failed call with an
/// integer code and the pair of status and code is in the table, and a success status with a failed envelope is not
/// trusted. The message of an error decides nothing.
/// </summary>
public sealed class CloudflareApiClientEnvelopeTests
{
    /// <summary>A marker that stands for something that must never be repeated in an exception or a log line.</summary>
    private const string BodyMarker = "BODY-MARKER-4711";

    /// <summary>Builds the body of a failed call.</summary>
    /// <param name="code">The numeric code of the one error.</param>
    /// <returns>The body.</returns>
    private static string Failed(int code)
    {
        return "{\"success\":false,\"errors\":[{\"code\":" + code + ",\"message\":\"" + BodyMarker
            + "\"}],\"messages\":[],\"result\":null}";
    }

    /// <summary>A 404 whose body is no failed envelope with an integer code is not the absence of a domain.</summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("404 page not found")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"success\":true,\"errors\":[{\"code\":10000,\"message\":\"x\"}]}")]
    [InlineData("{\"success\":false}")]
    [InlineData("{\"success\":false,\"errors\":[]}")]
    [InlineData("{\"success\":false,\"errors\":[null]}")]
    [InlineData("{\"success\":false,\"errors\":[{\"message\":\"x\"}]}")]
    [InlineData("{\"success\":false,\"errors\":[{\"code\":\"10000\",\"message\":\"x\"}]}")]
    [InlineData("{\"success\":false,\"errors\":[{\"code\":10000.5,\"message\":\"x\"}]}")]
    public async Task GetRegistrationAsync_NotFoundWithoutAnEnvelope_ThrowsInsteadOfClaimingAbsence(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, body);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains("HTTP 404", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A 404 with the envelope of a failed call is the absence of a domain, whatever the message.</summary>
    [Fact]
    public async Task GetRegistrationAsync_NotFoundWithAFailedEnvelope_IsAbsence()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, Failed(10000));

        var reply = await rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.NotFound, reply.Refusal);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>A success status whose envelope says the call failed is not trusted, on every kind of read.</summary>
    [Fact]
    public async Task Call_SuccessStatusWithSuccessFalse_Throws()
    {
        const string registration = "{\"success\":false,\"errors\":[],\"result\":{\"domain_name\":\"example.com\","
            + "\"status\":\"active\",\"expires_at\":\"2027-01-01T00:00:00Z\",\"auto_renew\":true,"
            + "\"privacy_mode\":\"off\",\"locked\":true}}";
        const string page = "{\"success\":false,\"result\":[],\"result_info\":{\"total_pages\":0}}";
        const string record = "{\"success\":false,\"result\":{\"id\":\"rec0001\"}}";
        var zone = new CloudflareZone("zone0001", new CloudflareDomainName("example.com"));

        var get = ClientRig.Answering(HttpStatusCode.OK, registration);
        var list = ClientRig.Answering(HttpStatusCode.OK, page);
        var zones = ClientRig.Answering(HttpStatusCode.OK, page);
        var records = ClientRig.Answering(HttpStatusCode.OK, page);
        var delete = ClientRig.Answering(HttpStatusCode.OK, record);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => get.Client.GetRegistrationAsync(get.Connection, get.Domain, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => list.Client.ListRegistrationsAsync(list.Connection, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => zones.Client.GetZoneAsync(zones.Connection, zones.Domain, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => records.Client.GetRecordsAsync(records.Connection, zone, null, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => delete.Client.DeleteRecordAsync(delete.Connection, zone, "rec0001", CancellationToken.None));
    }

    /// <summary>
    /// A success status whose envelope has no <c>success</c> member is not trusted, on every kind of read, because
    /// Cloudflare always sends it.
    /// </summary>
    [Fact]
    public async Task Call_SuccessStatusWithoutSuccessMember_Throws()
    {
        const string registration = "{\"errors\":[],\"result\":{\"domain_name\":\"example.com\","
            + "\"status\":\"active\",\"expires_at\":\"2027-01-01T00:00:00Z\",\"auto_renew\":true,"
            + "\"privacy_mode\":\"off\",\"locked\":true}}";
        const string page = "{\"result\":[],\"result_info\":{\"total_pages\":0}}";
        const string record = "{\"result\":{\"id\":\"rec0001\"}}";
        var zone = new CloudflareZone("zone0001", new CloudflareDomainName("example.com"));

        var get = ClientRig.Answering(HttpStatusCode.OK, registration);
        var list = ClientRig.Answering(HttpStatusCode.OK, page);
        var zones = ClientRig.Answering(HttpStatusCode.OK, page);
        var records = ClientRig.Answering(HttpStatusCode.OK, page);
        var delete = ClientRig.Answering(HttpStatusCode.OK, record);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => get.Client.GetRegistrationAsync(get.Connection, get.Domain, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => list.Client.ListRegistrationsAsync(list.Connection, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => zones.Client.GetZoneAsync(zones.Connection, zones.Domain, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => records.Client.GetRecordsAsync(records.Connection, zone, null, CancellationToken.None));
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => delete.Client.DeleteRecordAsync(delete.Connection, zone, "rec0001", CancellationToken.None));
    }

    /// <summary>The documented codes of the domain check are a refusal of the name, logged by status only.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData(1006)]
    [InlineData(1007)]
    [InlineData(1008)]
    public async Task CheckAvailabilityAsync_DocumentedRejection_IsARefusalLoggedWithoutTheBody(int code)
    {
        var rig = ClientRig.Answering(HttpStatusCode.BadRequest, Failed(code));

        var reply = await rig.Client.CheckAvailabilityAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.DomainRejected, reply.Refusal);
        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("HTTP 400", line, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, line, StringComparison.Ordinal);
    }

    /// <summary>A status with a code the table does not hold throws, and the message plays no part in it.</summary>
    /// <param name="status">The status.</param>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, 10000)]
    [InlineData(HttpStatusCode.BadRequest, 1001)]
    [InlineData(HttpStatusCode.Conflict, 1008)]
    [InlineData(HttpStatusCode.UnprocessableEntity, 10000)]
    public async Task CheckAvailabilityAsync_PairNotInTheTable_ThrowsWithoutTheBody(HttpStatusCode status, int code)
    {
        var rig = ClientRig.Answering(status, Failed(code));

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.CheckAvailabilityAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A rejected credential without the envelope of Cloudflare, such as a gateway page, throws.</summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ListRegistrationsAsync_RejectionWithoutAnEnvelope_Throws(HttpStatusCode status)
    {
        var rig = ClientRig.Answering(status, "<html>" + BodyMarker + "</html>");

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.ListRegistrationsAsync(rig.Connection, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The fake answers an address the API lacks with a 404 that is not an envelope, as a gateway would, and the client
    /// does not take it for the absence of a workflow.
    /// </summary>
    [Fact]
    public async Task GetWorkflowAsync_AddressTheApiLacks_ThrowsInsteadOfClaimingAbsence()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token);
        var http = new CloudflareHttp(
            new FakeTransport(server),
            CloudflareHarness.Deadline,
            new FakeTimeProvider(CloudflareHarness.Now));
        var client = new CloudflareApiClient(http, new RecordingLogger<CloudflareApiClient>());
        var sandbox = CloudflareHarness.CheckedConnection(true);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => client.GetWorkflowAsync(
                sandbox,
                new CloudflareDomainName("example.com"),
                CloudflareWorkflowKind.Transfer,
                CancellationToken.None));

        Assert.Contains("HTTP 404", thrown.Message, StringComparison.Ordinal);
        Assert.EndsWith("transfer-in-status", Assert.Single(server.Requests).RoutePath, StringComparison.Ordinal);
    }
}
