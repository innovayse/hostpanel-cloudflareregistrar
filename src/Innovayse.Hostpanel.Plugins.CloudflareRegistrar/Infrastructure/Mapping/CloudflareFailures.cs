using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// The one place that turns a refused call into a <see cref="CloudflareRefusal"/>. It reads the HTTP status only: the
/// documentation gives no error code for the Registrar calls, and the message of an error can echo what the caller
/// sent, so neither is read. Only a rejected credential (401 and 403) is a refusal on every call. Anything else is not
/// a refusal the plugin can act on and is left unclassified, so the caller throws and the host retries.
/// </summary>
internal static class CloudflareFailures
{
    /// <summary>Decides why Cloudflare refused a call.</summary>
    /// <param name="status">
    /// The HTTP status of the answer. 429 and 5xx never get here: they throw.
    /// </param>
    /// <param name="absenceIsKnown">
    /// Whether a 404 of this call means that the account does not hold the registration the call reads. The
    /// documentation names no status for it, so the status alone says it, and only for the read of one registration.
    /// </param>
    /// <returns>
    /// The refusal, or null when the answer is not one the plugin can act on: any status but 401, 403 and a 404 of a
    /// read of one registration.
    /// </returns>
    public static CloudflareRefusal? Classify(HttpStatusCode status, bool absenceIsKnown)
    {
        return status switch
        {
            HttpStatusCode.Unauthorized => CloudflareRefusal.AccessDenied,
            HttpStatusCode.Forbidden => CloudflareRefusal.AccessDenied,
            HttpStatusCode.NotFound when absenceIsKnown => CloudflareRefusal.NotFound,
            _ => null,
        };
    }
}
