using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;

/// <summary>
/// Sends a call over the host's transport and reads the answer within limits. Every request is built here, so the API
/// token is put in the authorization header of the request and nowhere else, and the address is the one fixed address
/// of the API.
/// </summary>
/// <remarks>
/// The whole call, from the first byte sent to the last byte read, runs under one deadline, and an answer longer than
/// <see cref="CloudflareLimits.MaxResponseBytes"/>, announced or read, is not read to the end. An answer that did not
/// come from the host, scheme and port of the API, for example after a redirect, is not trusted. Rate limiting (429),
/// a server error (5xx), a missed deadline and a transport failure, before or while the body is read, leave the result
/// unknown, so they throw; nothing here retries, because the host retries an operation and every operation reads the
/// state first.
/// </remarks>
internal sealed class CloudflareHttp
{
    /// <summary>The scheme of the authorization header.</summary>
    private const string AuthorizationScheme = "Bearer";

    /// <summary>The name of the header that asks for an answer at once (RFC 7240).</summary>
    private const string PreferHeader = "Prefer";

    /// <summary>The preference that asks Cloudflare to start a workflow and answer without waiting for it.</summary>
    private const string RespondAsyncPreference = "respond-async";

    /// <summary>The media type of every body, sent and expected.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The size of the chunk the body is read in.</summary>
    private const int ReadChunkBytes = 8192;

    /// <summary>The host's transport, the only way the plugin reaches Cloudflare.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The longest a whole call may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>The clock the deadline runs on, so a test can move it.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="CloudflareHttp"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline runs on.</param>
    public CloudflareHttp(IPanelTransport transport, TimeSpan deadline, TimeProvider time)
    {
        _transport = transport;
        _deadline = deadline;
        _time = time;
    }

    /// <summary>Sends a call and reads the answer.</summary>
    /// <param name="connection">The account; its token goes in the authorization header.</param>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body of an answer that is not rate limiting and not a server error.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare limited the rate, failed, could not be reached, broke off the answer, did not finish the answer
    /// before the deadline, gave an answer longer than the limit, or gave one that did not come from the API host. The
    /// cause of a transport failure is not kept, because its text can carry the address that was called.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<CloudflareHttpReply> SendAsync(
        CloudflareConnection connection,
        CloudflareCall call,
        CancellationToken ct)
    {
        using var deadline = new CancellationTokenSource(_deadline, _time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, call);
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                limit.Token);
            RequireApiHost(connection, call.Operation, response);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new CloudflareUnavailableException(
                    call.Operation,
                    CloudflareFailureKind.RateLimited,
                    (int)response.StatusCode);
            }

            if (CloudflareStatusRanges.IsServerError(response.StatusCode))
            {
                throw new CloudflareUnavailableException(
                    call.Operation,
                    CloudflareFailureKind.ServerError,
                    (int)response.StatusCode);
            }

            var body = await ReadBodyAsync(call.Operation, response.Content, limit.Token);
            return new CloudflareHttpReply(response.StatusCode, body);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // An answer that breaks off while its body is read is an IOException, not an HttpRequestException.
            throw new CloudflareUnavailableException(call.Operation, CloudflareFailureKind.Unreachable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CloudflareUnavailableException(call.Operation, CloudflareFailureKind.TimedOut);
        }
    }

    /// <summary>
    /// Refuses an answer that did not come from the host, scheme and port of the API. The transport may follow a
    /// redirect, and the body of another host, or of the same host over a plain connection, is not Cloudflare's.
    /// </summary>
    /// <param name="connection">The account, which names the address.</param>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="response">The answer.</param>
    /// <exception cref="CloudflareUnavailableException">The answer came from another address.</exception>
    private static void RequireApiHost(CloudflareConnection connection, string operation, HttpResponseMessage response)
    {
        var origin = response.RequestMessage?.RequestUri;
        var expected = connection.BaseUri;
        if (origin is null
            || !string.Equals(origin.Host, expected.Host, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origin.Scheme, expected.Scheme, StringComparison.OrdinalIgnoreCase)
            || origin.Port != expected.Port)
        {
            throw new CloudflareUnavailableException(operation, CloudflareFailureKind.RedirectedAway);
        }
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="call">The call.</param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(CloudflareConnection connection, CloudflareCall call)
    {
        var request = new HttpRequestMessage(call.Method, new Uri(connection.BaseUri, call.PathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue(AuthorizationScheme, connection.Token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.RespondAsync)
        {
            request.Headers.Add(PreferHeader, RespondAsyncPreference);
        }

        if (call.JsonBody is not null)
        {
            request.Content = new StringContent(call.JsonBody, Encoding.UTF8, JsonMediaType);
        }

        return request;
    }

    /// <summary>Reads the body of an answer, and stops as soon as it is longer than the limit.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">The token that carries the deadline.</param>
    /// <returns>The body as text.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The body is announced as longer than the limit, or turns out to be.
    /// </exception>
    private static async Task<string> ReadBodyAsync(string operation, HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > CloudflareLimits.MaxResponseBytes)
        {
            throw new CloudflareUnavailableException(operation, CloudflareFailureKind.TooLarge);
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), ct);
            if (read == 0)
            {
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            }

            if (buffer.Length + read > CloudflareLimits.MaxResponseBytes)
            {
                throw new CloudflareUnavailableException(operation, CloudflareFailureKind.TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }
    }
}
