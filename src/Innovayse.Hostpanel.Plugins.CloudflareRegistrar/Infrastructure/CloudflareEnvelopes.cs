using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>
/// Reads the envelope of an answer that came with a success status. Cloudflare wraps every answer in
/// <c>success</c>, <c>errors</c>, <c>messages</c> and <c>result</c>; a success status with <c>success</c> false is a
/// contradiction, and a contradiction is not trusted.
/// </summary>
internal static class CloudflareEnvelopes
{
    /// <summary>Reads the result of an answer.</summary>
    /// <typeparam name="T">The wire type of the result.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The result.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The body is not an envelope, says the call did not succeed, or holds no result of that shape.
    /// </exception>
    public static T ResultOf<T>(string operation, string body)
        where T : class
    {
        var envelope = CloudflareJson.Read<CloudflareResultWire<T>>(operation, body);
        RequireSucceeded(operation, envelope.Success);
        return envelope.Result
            ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer holds no result");
    }

    /// <summary>Reads a page of a list.</summary>
    /// <typeparam name="T">The wire type of one element.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>The page, which may still lack its result or its page count.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The body is not an envelope of a page, or says the call did not succeed.
    /// </exception>
    public static CloudflarePageWire<T> PageOf<T>(string operation, string body)
        where T : class
    {
        var page = CloudflareJson.Read<CloudflarePageWire<T>>(operation, body);
        RequireSucceeded(operation, page.Success);
        return page;
    }

    /// <summary>Refuses an answer whose success status goes with <c>success</c> false.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="success">The flag of the envelope; null when the member is missing.</param>
    /// <exception cref="CloudflareUnavailableException">The flag says the call did not succeed.</exception>
    private static void RequireSucceeded(string operation, bool? success)
    {
        if (success == false)
        {
            throw CloudflareUnavailableException.Unexpected(operation, "the answer says the call did not succeed");
        }
    }
}
