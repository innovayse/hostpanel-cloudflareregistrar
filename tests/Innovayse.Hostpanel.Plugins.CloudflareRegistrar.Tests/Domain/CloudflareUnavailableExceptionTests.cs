using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>
/// The one factory of the exception for an answer that is not what the documentation describes, which every place that
/// reads an answer uses.
/// </summary>
public sealed class CloudflareUnavailableExceptionTests
{
    /// <summary>The factory builds an unexpected failure that names the operation and the fixed phrase.</summary>
    [Fact]
    public void Unexpected_OperationAndDetail_IsAnUnexpectedFailureThatNamesBoth()
    {
        var exception = CloudflareUnavailableException.Unexpected(CloudflareOperations.GetZone, "the answer is odd");

        Assert.Equal(CloudflareFailureKind.Unexpected, exception.Kind);
        Assert.Equal("Cloudflare gave no usable answer to GetZone: Unexpected, the answer is odd.", exception.Message);
    }

    /// <summary>The status, when it is the point, is named in the message and nothing else of the answer is.</summary>
    [Fact]
    public void Unexpected_WithAStatus_NamesTheStatus()
    {
        var exception = CloudflareUnavailableException.Unexpected(CloudflareOperations.Register, "not documented", 409);

        Assert.Equal(
            "Cloudflare gave no usable answer to Register: Unexpected, HTTP 409, not documented.",
            exception.Message);
    }
}
