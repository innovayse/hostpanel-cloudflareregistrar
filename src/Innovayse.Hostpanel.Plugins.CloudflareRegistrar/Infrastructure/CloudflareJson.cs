using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>
/// The one JSON setup of the plugin: the default options of the serializer. Cloudflare's names are snake_case and each
/// wire record names its members with an attribute, so no naming policy is needed. Names are matched case sensitively
/// and a number must be a JSON number, never a string, so an answer that is not in the documented shape is not read as
/// if it were; a member that may be left out of a body says so on the wire record.
/// </summary>
internal static class CloudflareJson
{
    /// <summary>Writes a value as the body of a call.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="value">The value. It can carry personal data.</param>
    /// <returns>The JSON text.</returns>
    public static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value);
    }

    /// <summary>Reads a body that may or may not be JSON of the expected shape.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="body">The body as text.</param>
    /// <returns>The value, or null when the body is not JSON of that shape or is the JSON null.</returns>
    public static T? TryRead<T>(string body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads the body of an answer that Cloudflare must give in the documented shape.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body as text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="CloudflareUnavailableException">The body is not JSON of that shape.</exception>
    public static T Read<T>(string operation, string body)
        where T : class
    {
        return TryRead<T>(body)
            ?? throw new CloudflareUnavailableException(
                operation,
                CloudflareFailureKind.Unexpected,
                detail: "the answer is not JSON of the documented shape");
    }
}
