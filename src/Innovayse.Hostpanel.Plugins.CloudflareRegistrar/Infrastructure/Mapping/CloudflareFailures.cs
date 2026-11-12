using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// The one place that turns a refused call into a <see cref="CloudflareRefusal"/>. A refusal is placed from the HTTP
/// status and the numeric error code of the envelope, looked up in an explicit table; the message of an error can echo
/// what the caller sent, so it is never read. An answer that is not a Cloudflare envelope that says it failed, with at
/// least one integer code, is not Cloudflare's own refusal (a proxy or a gateway can answer 401, 403 or 404 too), and a
/// pair that is not in the table is not a refusal the plugin can act on: both are left unclassified, so the caller
/// throws and the host retries.
/// </summary>
internal static class CloudflareFailures
{
    /// <summary>
    /// The refusals the plugin acts on: the status, the error code it comes with, and what it means. A null code
    /// stands for any code of a valid envelope, because the documentation names the status and gives the code 10000 to
    /// nearly every failure of the Registrar calls.
    /// </summary>
    private static readonly (HttpStatusCode Status, int? Code, CloudflareRefusal Refusal)[] Table =
    [
        (HttpStatusCode.Unauthorized, null, CloudflareRefusal.AccessDenied),
        (HttpStatusCode.Forbidden, null, CloudflareRefusal.AccessDenied),
        (HttpStatusCode.NotFound, null, CloudflareRefusal.NotFound),
        (HttpStatusCode.BadRequest, 1006, CloudflareRefusal.DomainRejected),
        (HttpStatusCode.BadRequest, 1007, CloudflareRefusal.DomainRejected),
        (HttpStatusCode.BadRequest, 1008, CloudflareRefusal.DomainRejected),
    ];

    /// <summary>Decides why Cloudflare refused a call.</summary>
    /// <param name="status">
    /// The HTTP status of the answer. 429 and 5xx never get here: they throw.
    /// </param>
    /// <param name="envelope">
    /// The body of the answer read as an envelope, or null when it is not JSON of that shape.
    /// </param>
    /// <param name="absenceIsKnown">
    /// Whether a 404 of this call means that the account does not hold the registration or the workflow the call reads.
    /// </param>
    /// <returns>
    /// The refusal, or null when the answer is not one the plugin can act on: the body is not an envelope with success
    /// false and an integer code, the pair of status and code is not in the table, or a 404 answers a call that does
    /// not read one registration or workflow.
    /// </returns>
    public static CloudflareRefusal? Classify(
        HttpStatusCode status,
        CloudflareEnvelopeWire? envelope,
        bool absenceIsKnown)
    {
        if (CodesOf(envelope) is not { } codes)
        {
            return null;
        }

        var refusal = Table
            .Where(rule => rule.Status == status && (rule.Code is null || codes.Contains(rule.Code.Value)))
            .Select(rule => (CloudflareRefusal?)rule.Refusal)
            .FirstOrDefault();
        return refusal == CloudflareRefusal.NotFound && !absenceIsKnown ? null : refusal;
    }

    /// <summary>Reads the integer codes out of the envelope of a failed call.</summary>
    /// <param name="envelope">The envelope, or null.</param>
    /// <returns>
    /// The codes, or null when the envelope is missing, does not say <c>success</c> is false, or holds no integer code.
    /// </returns>
    private static List<int>? CodesOf(CloudflareEnvelopeWire? envelope)
    {
        if (envelope is not { Success: false, Errors: { } errors })
        {
            return null;
        }

        var codes = errors
            .OfType<CloudflareErrorWire>()
            .Select(error => error.Code)
            .OfType<int>()
            .ToList();
        return codes.Count == 0 ? null : codes;
    }
}
