using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
/// The send and the read of the body each run under the deadline, and an answer longer than
/// <see cref="CloudflareLimits.MaxResponseBytes"/>, announced or read, is not read to the end. An answer that did not
/// come from the host, scheme and port of the API, for example after a redirect, is not trusted. Rate limiting (429),
/// a server error (5xx), a missed deadline and a transport failure, before or while the body is read, leave the result
/// unknown, so they throw; nothing here retries, because the host retries an operation and every operation reads the
/// state first. The bounded send and read are the SDK's <see cref="PluginHttp"/>; this class only maps its faults to
/// <see cref="CloudflareUnavailableException"/>.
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

    /// <summary>The host's transport, the only way the plugin reaches Cloudflare.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The longest a send, and the longest a read of the body, may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>The bounded send and read, on the clock the deadline runs on so a test can move it.</summary>
    private readonly PluginHttp _http;

    /// <summary>Initializes a new instance of the <see cref="CloudflareHttp"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="deadline">The longest a send, and the longest a read of the body, may take.</param>
    /// <param name="time">The clock the deadline runs on.</param>
    public CloudflareHttp(IPanelTransport transport, TimeSpan deadline, TimeProvider time)
    {
        _transport = transport;
        _deadline = deadline;
        _http = new PluginHttp(time);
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
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(connection, call);
            using var response = await _http.SendAsync(client, request, _deadline, ct);
            PluginHttp.EnsureFinalHost(response, connection.BaseUri);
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

            var body = await _http.ReadBoundedAsync(response, CloudflareLimits.MaxResponseBytes, _deadline, ct);
            return new CloudflareHttpReply(response.StatusCode, Encoding.UTF8.GetString(body));
        }
        catch (PluginHttpException exception)
        {
            throw new CloudflareUnavailableException(call.Operation, KindOf(exception.Fault));
        }
    }

    /// <summary>Maps a fault of the SDK's HTTP helper to the kind of failure the plugin reports.</summary>
    /// <param name="fault">The fault.</param>
    /// <returns>The kind of failure.</returns>
    private static CloudflareFailureKind KindOf(PluginHttpFault fault)
    {
        return fault switch
        {
            PluginHttpFault.TooLarge => CloudflareFailureKind.TooLarge,
            PluginHttpFault.UnexpectedHost => CloudflareFailureKind.RedirectedAway,
            PluginHttpFault.TimedOut => CloudflareFailureKind.TimedOut,
            _ => CloudflareFailureKind.Unreachable,
        };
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
}
