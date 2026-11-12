using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// What the client does with a call that failed: a refusal for a rejected credential, an exception for everything it
/// cannot place, and a log that never carries a body.
/// </summary>
public sealed class CloudflareApiClientFailureTests
{
    /// <summary>A marker that stands for something that must never be repeated in a log line or an exception.</summary>
    private const string BodyMarker = "BODY-MARKER-4711";

    /// <summary>Builds the body of a failed call in the envelope Cloudflare uses.</summary>
    /// <param name="code">The numeric code of the one error.</param>
    /// <param name="message">The message of the error.</param>
    /// <returns>The body.</returns>
    private static string Failure(int code, string message)
    {
        return "{\"success\":false,\"errors\":[{\"code\":" + code + ",\"message\":\"" + message
            + "\"}],\"messages\":[],\"result\":null}";
    }

    /// <summary>A rejected credential is a refusal, and the log line names the operation and the status only.</summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Call_RejectedCredential_IsAnAccessRefusalLoggedWithoutTheBody(HttpStatusCode status)
    {
        var rig = ClientRig.Answering(status, Failure(10000, BodyMarker));

        var reply = await rig.Client.GetZoneAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.AccessDenied, reply.Refusal);
        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains(CloudflareOperations.GetZone, line, StringComparison.Ordinal);
        Assert.Contains($"HTTP {(int)status}", line, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, line, StringComparison.Ordinal);
        Assert.DoesNotContain(CloudflareHarness.Token, line, StringComparison.Ordinal);
        Assert.DoesNotContain("example.com", line, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal the documentation does not describe throws, whatever the body says, so no purchase is reported as
    /// refused on a guess; the exception names the operation and the status and never the body.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task Call_UndocumentedRefusal_ThrowsWithoutTheBody(HttpStatusCode status)
    {
        var rig = ClientRig.Answering(status, Failure(1, BodyMarker));
        var registration = new CloudflareRegistration(rig.Domain, 1, true, false, FakeContacts.Host());

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.RegisterAsync(rig.Connection, registration, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains(CloudflareOperations.Register, thrown.Message, StringComparison.Ordinal);
        Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("jane.doe", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A 404 is the absence of a registration only on the read of one registration.</summary>
    [Fact]
    public async Task Call_NotFoundOnAnyOtherCall_ThrowsInsteadOfClaimingAbsence()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, BodyMarker);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.SetAutoRenewAsync(rig.Connection, rig.Domain, true, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>Rate limiting and server errors throw, so the host retries, and the body stays out of it.</summary>
    /// <param name="status">The status.</param>
    /// <param name="kind">The number of the kind of the exception.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, (int)CloudflareFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, (int)CloudflareFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, (int)CloudflareFailureKind.ServerError)]
    public async Task Call_RateLimitOrServerError_ThrowsWithTheKind(HttpStatusCode status, int kind)
    {
        var rig = ClientRig.Answering(status, BodyMarker);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.ListRegistrationsAsync(rig.Connection, CancellationToken.None));

        Assert.Equal((CloudflareFailureKind)kind, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>An answer that is not JSON of the documented shape throws without the body.</summary>
    [Fact]
    public async Task Call_AnswerThatIsNotJson_ThrowsWithoutTheBody()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, BodyMarker);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>The token is in the header of every call and nowhere in the address or the body.</summary>
    [Fact]
    public async Task Call_AnyCall_KeepsTheTokenInTheHeaderOnly()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK, "{\"success\":true,\"result\":{\"state\":\"succeeded\",\"completed\":true}}");

        await rig.Client.SetAutoRenewAsync(rig.Connection, rig.Domain, true, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal("Bearer " + CloudflareHarness.Token, request.Authorization);
        Assert.DoesNotContain(CloudflareHarness.Token, request.PathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(CloudflareHarness.Token, request.Body, StringComparison.Ordinal);
    }
}
