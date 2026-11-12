using System.Text;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>One error of the envelope of a failed answer, in Cloudflare's JSON.</summary>
/// <param name="Code">The numeric code of the error. It must be a JSON integer, never a string.</param>
/// <param name="Message">
/// The sentence of the error. It can echo what the caller sent, so it is never logged, never put in an exception and
/// never used to decide anything; it is here because the documented shape has it.
/// </param>
internal sealed record CloudflareErrorWire(
    [property: JsonPropertyName("code")] int? Code,
    [property: JsonPropertyName("message")] string? Message)
{
    /// <summary>Prints the record without its message, which can echo what the caller sent.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Code = ").Append(Code);
        return true;
    }
}
