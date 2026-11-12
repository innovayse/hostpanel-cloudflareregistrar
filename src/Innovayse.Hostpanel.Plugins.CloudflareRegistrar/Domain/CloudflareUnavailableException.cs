using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// Cloudflare did not give an answer the plugin can act on: it limited the rate (429), failed (5xx), did not answer in
/// time, could not be reached, gave an answer that is too long or from another host, or gave one that is not what the
/// documentation describes. Whether the call took effect is not known, so the plugin throws and the host retries;
/// every operation reads the state first, so the retry is safe. The message names the operation, the kind and the
/// status, never the response body or the cause of a transport failure.
/// </summary>
internal sealed class CloudflareUnavailableException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="CloudflareUnavailableException"/> class.</summary>
    /// <param name="operation">The name of the operation, one of the documented operation constants.</param>
    /// <param name="kind">Why no usable answer came.</param>
    /// <param name="status">The HTTP status, or null when no answer arrived.</param>
    /// <param name="detail">A fixed phrase of the plugin that says what was wrong, or null.</param>
    public CloudflareUnavailableException(
        string operation,
        CloudflareFailureKind kind,
        int? status = null,
        string? detail = null)
        : base(Describe(operation, kind, status, detail))
    {
        Kind = kind;
    }

    /// <summary>Gets why no usable answer came.</summary>
    public CloudflareFailureKind Kind { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="status">The status, or null.</param>
    /// <param name="detail">The detail, or null.</param>
    /// <returns>The message.</returns>
    private static string Describe(string operation, CloudflareFailureKind kind, int? status, string? detail)
    {
        var message = $"Cloudflare gave no usable answer to {operation}: {kind}";
        if (status is { } code)
        {
            message += $", HTTP {code}";
        }

        return detail is null ? message + "." : message + $", {detail}.";
    }
}
