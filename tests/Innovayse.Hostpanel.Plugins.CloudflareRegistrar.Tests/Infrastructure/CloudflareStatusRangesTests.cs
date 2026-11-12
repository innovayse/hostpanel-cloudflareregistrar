using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The ranges of HTTP statuses are written once and have the edges they should.</summary>
public sealed class CloudflareStatusRangesTests
{
    /// <summary>A status is a success from 200 up to, and not including, 300.</summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">Whether it is a success.</param>
    [Theory]
    [InlineData(199, false)]
    [InlineData(200, true)]
    [InlineData(204, true)]
    [InlineData(299, true)]
    [InlineData(300, false)]
    [InlineData(404, false)]
    public void IsSuccess_Status_IsTrueOnlyFrom200To299(int status, bool expected)
    {
        Assert.Equal(expected, CloudflareStatusRanges.IsSuccess((HttpStatusCode)status));
    }

    /// <summary>A status is a server error from 500 up.</summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">Whether it is a server error.</param>
    [Theory]
    [InlineData(429, false)]
    [InlineData(499, false)]
    [InlineData(500, true)]
    [InlineData(503, true)]
    public void IsServerError_Status_IsTrueFrom500(int status, bool expected)
    {
        Assert.Equal(expected, CloudflareStatusRanges.IsServerError((HttpStatusCode)status));
    }
}
