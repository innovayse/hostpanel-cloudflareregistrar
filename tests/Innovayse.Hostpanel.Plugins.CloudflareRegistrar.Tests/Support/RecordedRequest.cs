namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>One request a fake Cloudflare received, as the plugin sent it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The scheme the request was addressed to.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="PathAndQuery">The escaped path and query, starting with a slash.</param>
/// <param name="Authorization">The authorization header as sent, scheme and parameter, or an empty text.</param>
/// <param name="Prefer">The preferences of the Prefer header as sent, joined with commas, or an empty text.</param>
/// <param name="Body">The body as text, or an empty text when there was none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string PathAndQuery,
    string Authorization,
    string Prefer,
    string Body)
{
    /// <summary>The path every call of the API starts with.</summary>
    private const string ApiPath = "/client/v4/";

    /// <summary>Gets the path and query below the path of the API, without a leading slash.</summary>
    public string Route => PathAndQuery.StartsWith(ApiPath, StringComparison.Ordinal)
        ? PathAndQuery[ApiPath.Length..]
        : PathAndQuery;

    /// <summary>Gets the path below the path of the API, without the query.</summary>
    public string RoutePath => Route.Split('?')[0];

    /// <summary>Records a request a fake handler received.</summary>
    /// <param name="request">The request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The request as recorded.</returns>
    /// <exception cref="InvalidOperationException">The request has no address.</exception>
    public static async Task<RecordedRequest> ReadAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        var authorization = request.Headers.Authorization is { } header
            ? header.Scheme + " " + header.Parameter
            : string.Empty;
        var prefer = request.Headers.TryGetValues("Prefer", out var preferences)
            ? string.Join(',', preferences)
            : string.Empty;
        return new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.PathAndQuery,
            authorization,
            prefer,
            body);
    }
}
