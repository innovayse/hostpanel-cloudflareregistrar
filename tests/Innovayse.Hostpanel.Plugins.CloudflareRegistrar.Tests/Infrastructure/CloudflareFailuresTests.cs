using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// A refused call is placed from its HTTP status alone, and only for the statuses that mean something on every call.
/// </summary>
public sealed class CloudflareFailuresTests
{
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
        Assert.Equal(CloudflareRefusal.AccessDenied, CloudflareFailures.Classify(status, absenceIsKnown));
    }

    /// <summary>A 404 means the account holds no such registration only for the read of one registration.</summary>
    [Fact]
    public void Classify_NotFound_IsAbsenceOnlyWhereAbsenceIsKnown()
    {
        Assert.Equal(CloudflareRefusal.NotFound, CloudflareFailures.Classify(HttpStatusCode.NotFound, true));
        Assert.Null(CloudflareFailures.Classify(HttpStatusCode.NotFound, false));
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
        Assert.Null(CloudflareFailures.Classify(status, true));
        Assert.Null(CloudflareFailures.Classify(status, false));
    }
}
