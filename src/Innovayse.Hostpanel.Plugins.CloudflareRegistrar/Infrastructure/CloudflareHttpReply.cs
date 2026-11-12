using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>What Cloudflare answered to a call, read completely and within the limits.</summary>
/// <param name="Status">The HTTP status. 429 and 5xx never get this far: they throw.</param>
/// <param name="Body">The body as text. It can carry personal data and is never logged.</param>
internal sealed record CloudflareHttpReply(HttpStatusCode Status, string Body)
{
    /// <summary>Gets a value that says whether the status is a success status.</summary>
    public bool IsSuccess => CloudflareStatusRanges.IsSuccess(Status);

    /// <summary>Prints the record without its body, which can carry personal data.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Status = ").Append((int)Status);
        builder.Append(", Body = ").Append(Body.Length).Append(" characters");
        return true;
    }
}
