using System.Net;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>The ranges of HTTP statuses the plugin tells apart, written once.</summary>
internal static class CloudflareStatusRanges
{
    /// <summary>The first status of the successful answers.</summary>
    private const int FirstSuccess = 200;

    /// <summary>The first status after the successful answers.</summary>
    private const int FirstRedirect = 300;

    /// <summary>The first status of the server errors.</summary>
    private const int FirstServerError = 500;

    /// <summary>Tells whether a status is a success status.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>True for 200 to 299.</returns>
    public static bool IsSuccess(HttpStatusCode status)
    {
        return (int)status is >= FirstSuccess and < FirstRedirect;
    }

    /// <summary>Tells whether a status says the server failed.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>True for 500 and above.</returns>
    public static bool IsServerError(HttpStatusCode status)
    {
        return (int)status >= FirstServerError;
    }
}
