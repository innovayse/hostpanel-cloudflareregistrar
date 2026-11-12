using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// A refused call is placed from its HTTP status and the numeric code of its envelope, looked up in a fixed table, and
/// only when the body really is an envelope of a failed call; the message of an error is never read.
/// </summary>
public sealed class CloudflareFailuresTests
{
    /// <summary>The message the envelopes of these tests carry; no decision may depend on it.</summary>
    private const string Message = "Domain not found";

    /// <summary>Builds the envelope of a failed call with the given error codes.</summary>
    /// <param name="codes">The codes of the errors, in order.</param>
    /// <returns>The envelope.</returns>
    private static CloudflareEnvelopeWire Failed(params int[] codes)
    {
        return new CloudflareEnvelopeWire(
            false,
            codes.Select(code => (CloudflareErrorWire?)new CloudflareErrorWire(code, Message)).ToList());
    }

    /// <summary>A rejected credential is an access refusal on every call.</summary>
    /// <param name="status">The status.</param>
    /// <param name="absenceIsKnown">Whether the call reads one registration.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    public void Classify_RejectedCredential_IsAccessDenied(HttpStatusCode status, bool absenceIsKnown)
    {
        Assert.Equal(
            CloudflareRefusal.AccessDenied,
            CloudflareFailures.Classify(status, Failed(10000), absenceIsKnown));
    }

    /// <summary>A 404 means the account holds no such thing only for a read that can tell.</summary>
    [Fact]
    public void Classify_NotFound_IsAbsenceOnlyWhereAbsenceIsKnown()
    {
        Assert.Equal(
            CloudflareRefusal.NotFound,
            CloudflareFailures.Classify(HttpStatusCode.NotFound, Failed(10000), true));
        Assert.Null(CloudflareFailures.Classify(HttpStatusCode.NotFound, Failed(10000), false));
    }

    /// <summary>
    /// An answer that is not the envelope of a failed call, with an integer code, is not a refusal of Cloudflare, so
    /// no status of it is acted on.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public void Classify_BodyThatIsNoFailedEnvelope_IsNotARefusalToActOn(HttpStatusCode status)
    {
        var successTrue = new CloudflareEnvelopeWire(true, [new CloudflareErrorWire(10000, Message)]);
        var successMissing = new CloudflareEnvelopeWire(null, [new CloudflareErrorWire(10000, Message)]);
        var errorsMissing = new CloudflareEnvelopeWire(false, null);
        var errorsEmpty = new CloudflareEnvelopeWire(false, []);
        var codeMissing = new CloudflareEnvelopeWire(false, [new CloudflareErrorWire(null, Message)]);
        var elementNull = new CloudflareEnvelopeWire(false, [null]);

        Assert.Null(CloudflareFailures.Classify(status, null, true));
        Assert.Null(CloudflareFailures.Classify(status, successTrue, true));
        Assert.Null(CloudflareFailures.Classify(status, successMissing, true));
        Assert.Null(CloudflareFailures.Classify(status, errorsMissing, true));
        Assert.Null(CloudflareFailures.Classify(status, errorsEmpty, true));
        Assert.Null(CloudflareFailures.Classify(status, codeMissing, true));
        Assert.Null(CloudflareFailures.Classify(status, elementNull, true));
    }

    /// <summary>The documented codes of the domain check are a refusal of the name.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData(1006)]
    [InlineData(1007)]
    [InlineData(1008)]
    public void Classify_DomainCheckCodes_AreADomainRejection(int code)
    {
        Assert.Equal(
            CloudflareRefusal.DomainRejected,
            CloudflareFailures.Classify(HttpStatusCode.BadRequest, Failed(code), false));
    }

    /// <summary>Any one code of the table among the codes of the envelope is enough.</summary>
    [Fact]
    public void Classify_CodeAmongSeveral_IsFound()
    {
        Assert.Equal(
            CloudflareRefusal.DomainRejected,
            CloudflareFailures.Classify(HttpStatusCode.BadRequest, Failed(10000, 1008), false));
    }

    /// <summary>A pair of status and code that is not in the table is not a refusal, whatever the message.</summary>
    [Fact]
    public void Classify_PairNotInTheTable_IsNotARefusalToActOn()
    {
        Assert.Null(CloudflareFailures.Classify(HttpStatusCode.BadRequest, Failed(10000), true));
        Assert.Null(CloudflareFailures.Classify(HttpStatusCode.BadRequest, Failed(1001), true));
        Assert.Null(CloudflareFailures.Classify(HttpStatusCode.UnprocessableEntity, Failed(1008), true));
    }

    /// <summary>
    /// Every other status is not a refusal the plugin can act on, whatever the body of the answer said: it is left
    /// unclassified so the caller throws and the host retries.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.Redirect)]
    [InlineData(HttpStatusCode.NotModified)]
    public void Classify_AnyOtherStatus_IsNotARefusalToActOn(HttpStatusCode status)
    {
        Assert.Null(CloudflareFailures.Classify(status, Failed(10000), true));
        Assert.Null(CloudflareFailures.Classify(status, Failed(10000), false));
    }
}
