using System.Text;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>One call to Cloudflare, ready to be sent.</summary>
/// <param name="Operation">The name of the operation, one of the documented operation constants.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The escaped path and query, starting with a slash.</param>
/// <param name="JsonBody">The JSON body, or null for a call without one. It can carry personal data.</param>
/// <param name="NotFoundIsAbsence">
/// Whether a 404 answer to this call means that the account does not hold the registration or the workflow it reads.
/// The documentation shows "not found" under its 4XX answer without naming the status, so a 404 means it only when the
/// body is a Cloudflare envelope with success false and an integer error code; for any other call, and for any other
/// body, a 404 is not understood.
/// </param>
/// <param name="RespondAsync">
/// Whether the call asks Cloudflare to answer at once and let the workflow run (<c>Prefer: respond-async</c>), instead
/// of holding the connection while it finishes, which can outlast the deadline and lose the answer.
/// </param>
internal sealed record CloudflareCall(
    string Operation,
    HttpMethod Method,
    string PathAndQuery,
    string? JsonBody = null,
    bool NotFoundIsAbsence = false,
    bool RespondAsync = false)
{
    /// <summary>Prints the record without its path and body, which carry a domain and personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Operation = ").Append(Operation);
        builder.Append(", Method = ").Append(Method);
        return true;
    }
}
