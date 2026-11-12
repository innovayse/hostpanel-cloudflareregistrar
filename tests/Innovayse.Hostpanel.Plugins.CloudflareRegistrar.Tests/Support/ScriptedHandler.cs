using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>An HTTP message handler that answers as a test scripted it and records what it was sent.</summary>
internal sealed class ScriptedHandler : HttpMessageHandler
{
    /// <summary>Answers a request; it may wait, fail or return content of any size.</summary>
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _script;

    /// <summary>Initializes a new instance of the <see cref="ScriptedHandler"/> class.</summary>
    /// <param name="script">Answers a request.</param>
    public ScriptedHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> script)
    {
        _script = script;
    }

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Builds a handler that answers every request with one status and one JSON body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body as text.</param>
    /// <returns>The handler.</returns>
    public static ScriptedHandler Always(HttpStatusCode status, string body)
    {
        return new ScriptedHandler((_, _) => Task.FromResult(Reply(status, body)));
    }

    /// <summary>Builds a response with a JSON body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body as text.</param>
    /// <returns>The response.</returns>
    public static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(await RecordedRequest.ReadAsync(request, cancellationToken));
        var response = await _script(request, cancellationToken);

        // A real handler tells the response which request it answers; a script that names another one is a redirect.
        response.RequestMessage ??= request;
        return response;
    }
}
