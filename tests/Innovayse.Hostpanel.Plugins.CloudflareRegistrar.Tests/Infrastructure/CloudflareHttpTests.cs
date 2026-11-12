using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// What the plugin sends and how it reads the answer: the header, the address, the limits and the deadline.
/// </summary>
public sealed class CloudflareHttpTests
{
    /// <summary>A marker that stands for something that must never be repeated in an exception.</summary>
    private const string BodyMarker = "BODY-MARKER-4711";

    /// <summary>Builds the client over a handler.</summary>
    /// <param name="handler">The handler.</param>
    /// <param name="time">The clock the deadline runs on, or null for one the test never moves.</param>
    /// <returns>The client.</returns>
    private static CloudflareHttp Http(ScriptedHandler handler, FakeTimeProvider? time = null)
    {
        return new CloudflareHttp(
            new FakeTransport(handler),
            CloudflareHarness.Deadline,
            time ?? new FakeTimeProvider(CloudflareHarness.Now));
    }

    /// <summary>Builds a read call.</summary>
    /// <param name="path">The path below the path of the API.</param>
    /// <returns>The call.</returns>
    private static CloudflareCall Get(string path = "zones")
    {
        return new CloudflareCall(CloudflareOperations.GetZone, HttpMethod.Get, path);
    }

    /// <summary>The token goes in the authorization header and nowhere else.</summary>
    [Fact]
    public async Task SendAsync_Request_CarriesTheTokenOnlyInTheAuthorizationHeader()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.OK, "{}");
        var call = new CloudflareCall(CloudflareOperations.SetAutoRenew, HttpMethod.Patch, "zones/zone0001", "{}");

        await Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), call, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + CloudflareHarness.Token, request.Authorization);
        Assert.DoesNotContain(CloudflareHarness.Token, request.PathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(CloudflareHarness.Token, request.Body, StringComparison.Ordinal);
        Assert.Equal("{}", request.Body);
    }

    /// <summary>
    /// The address is always the one host of the API on port 443 over https, joined with the path of the call, in
    /// production and in test mode alike.
    /// </summary>
    [Fact]
    public async Task SendAsync_Request_GoesToTheFixedHostOfTheApi()
    {
        var live = ScriptedHandler.Always(HttpStatusCode.OK, "{}");
        var test = ScriptedHandler.Always(HttpStatusCode.OK, "{}");

        var call = Get("zones?name=example.com");

        await Http(live).SendAsync(CloudflareHarness.CheckedConnection(), call, CancellationToken.None);
        await Http(test).SendAsync(CloudflareHarness.CheckedConnection(true), call, CancellationToken.None);

        foreach (var request in live.Requests.Concat(test.Requests))
        {
            Assert.Equal("https", request.Scheme);
            Assert.Equal("api.cloudflare.com", request.Host);
            Assert.Equal(443, request.Port);
            Assert.Equal("/client/v4/zones?name=example.com", request.PathAndQuery);
        }
    }

    /// <summary>A refusal of the API is returned with its status and its body, not thrown.</summary>
    [Fact]
    public async Task SendAsync_ClientError_IsReturnedNotThrown()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.UnprocessableEntity, "{\"success\":false}");

        var reply = await Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reply.Status);
        Assert.False(reply.IsSuccess);
        Assert.Equal("{\"success\":false}", reply.Body);
    }

    /// <summary>Rate limiting leaves the result unknown, so it throws and the body is not in the message.</summary>
    [Fact]
    public async Task SendAsync_TooManyRequests_ThrowsWithoutTheBody()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.TooManyRequests, BodyMarker);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.RateLimited, thrown.Kind);
        Assert.Contains("HTTP 429", thrown.Message, StringComparison.Ordinal);
        Assert.Contains(CloudflareOperations.GetZone, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every server error leaves the result unknown, so it throws and the body is not in the message.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task SendAsync_ServerError_ThrowsWithoutTheBody(HttpStatusCode status)
    {
        var handler = ScriptedHandler.Always(status, BodyMarker);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.ServerError, thrown.Kind);
        Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A call that does not finish before the deadline throws as timed out, with no status.</summary>
    [Fact]
    public async Task SendAsync_NoAnswerBeforeTheDeadline_ThrowsTimedOutWithoutAStatus()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });

        var time = new FakeTimeProvider(CloudflareHarness.Now);
        var connection = CloudflareHarness.CheckedConnection();
        var pending = Http(handler, time).SendAsync(connection, Get(), CancellationToken.None);
        time.Advance(CloudflareHarness.Deadline);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(() => pending);

        Assert.Equal(CloudflareFailureKind.TimedOut, thrown.Kind);
        Assert.DoesNotContain("HTTP", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A cancellation nobody asked for, such as the timeout of the host's own transport, is a missed deadline, not a
    /// cancellation by the caller.
    /// </summary>
    [Fact]
    public async Task SendAsync_CancellationNobodyAskedFor_ThrowsTimedOut()
    {
        var handler = new ScriptedHandler(
            (_, _) => Task.FromException<HttpResponseMessage>(new TaskCanceledException()));

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>The deadline also covers the body: a body that never ends is cut off when the time is up.</summary>
    [Fact]
    public async Task SendAsync_BodyThatStalls_ThrowsTimedOutAtTheDeadline()
    {
        var stalling = new StallingStream();
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(stalling),
        }));

        var time = new FakeTimeProvider(CloudflareHarness.Now);
        var connection = CloudflareHarness.CheckedConnection();
        var pending = Http(handler, time).SendAsync(connection, Get(), CancellationToken.None);
        await stalling.ReadEntered;
        time.Advance(CloudflareHarness.Deadline);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(() => pending);

        Assert.Equal(CloudflareFailureKind.TimedOut, thrown.Kind);
        Assert.DoesNotContain("HTTP", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A call that is not past its deadline yet is still waiting for the answer.</summary>
    [Fact]
    public async Task SendAsync_ClockShortOfTheDeadline_KeepsWaiting()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        using var source = new CancellationTokenSource();
        var time = new FakeTimeProvider(CloudflareHarness.Now);
        var pending = Http(handler, time).SendAsync(CloudflareHarness.CheckedConnection(), Get(), source.Token);

        time.Advance(CloudflareHarness.Deadline - TimeSpan.FromSeconds(1));

        Assert.False(pending.IsCompleted);
        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>A caller that cancels gets a cancellation, not an unavailable Cloudflare.</summary>
    [Fact]
    public async Task SendAsync_CallerCancels_ThrowsOperationCanceled()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        using var source = new CancellationTokenSource();
        var pending = Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>A body that never ends is not read to the end: the read stops at the limit.</summary>
    [Fact]
    public async Task SendAsync_EndlessBody_StopsAtTheLimit()
    {
        var endless = new EndlessStream();
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(endless),
        }));

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.TooLarge, thrown.Kind);
        var limit = CloudflareLimits.MaxResponseBytes + 16384;
        Assert.True(endless.BytesServed <= limit, "The reader went on past the limit.");
    }

    /// <summary>
    /// An answer that announces a length over the limit is refused before a byte of the body is read.
    /// </summary>
    [Fact]
    public async Task SendAsync_AnnouncedLengthOverTheLimit_ThrowsWithoutReadingTheBody()
    {
        var endless = new EndlessStream();
        var handler = new ScriptedHandler((_, _) =>
        {
            var content = new StreamContent(endless);
            content.Headers.ContentLength = CloudflareLimits.MaxResponseBytes + 1L;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.TooLarge, thrown.Kind);
        Assert.Equal(0, endless.BytesServed);
    }

    /// <summary>A body exactly at the limit is read whole.</summary>
    [Fact]
    public async Task SendAsync_BodyAtTheLimit_IsReadWhole()
    {
        var body = new string('a', CloudflareLimits.MaxResponseBytes);
        var handler = ScriptedHandler.Always(HttpStatusCode.OK, body);

        var reply = await Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None);

        Assert.Equal(body.Length, reply.Body.Length);
    }

    /// <summary>
    /// An answer that comes from another host, as after a redirect the transport followed, is not from Cloudflare,
    /// whatever it says.
    /// </summary>
    [Fact]
    public async Task SendAsync_AnswerFromAnotherHost_ThrowsWithoutReadingIt()
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, BodyMarker);
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://other.example.test/zones");
            return Task.FromResult(response);
        });

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.RedirectedAway, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("other.example.test", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer from the host of the API over another scheme or on another port is not Cloudflare's either.
    /// </summary>
    /// <param name="scheme">The scheme of the address the answer came from.</param>
    /// <param name="port">The port of the address the answer came from.</param>
    [Theory]
    [InlineData("http", 443)]
    [InlineData("https", 8443)]
    public async Task SendAsync_AnswerFromAnotherSchemeOrPort_ThrowsWithoutReadingIt(string scheme, int port)
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, BodyMarker);
            var origin = new UriBuilder(CloudflareHarness.CheckedConnection().BaseUri) { Scheme = scheme, Port = port };
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, origin.Uri);
            return Task.FromResult(response);
        });

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.RedirectedAway, thrown.Kind);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A failure of the transport throws as an unreachable Cloudflare without its cause, whose text and inner
    /// exceptions can carry the address that was called.
    /// </summary>
    [Fact]
    public async Task SendAsync_TransportFailure_ThrowsUnreachableWithoutTheCause()
    {
        var handler = new ScriptedHandler((_, _) => Task.FromException<HttpResponseMessage>(
            new HttpRequestException("connect to hidden-host.example.test failed", new IOException("socket detail"))));

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("hidden-host", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("socket detail", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A connection that breaks off while the body is read throws as an unreachable Cloudflare without its cause, as a
    /// failure before the answer does, whether the stream reports it as an I/O failure or as the HTTP kind of one.
    /// </summary>
    /// <param name="useHttpFailure">Whether the stream throws the HTTP kind of I/O failure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_BodyThatBreaksOff_ThrowsUnreachableWithoutTheCause(bool useHttpFailure)
    {
        var inner = new IOException("socket detail");
        Exception failure = useHttpFailure
            ? new HttpIOException(HttpRequestError.ResponseEnded, "connection to hidden-host.example.test lost", inner)
            : new IOException("connection to hidden-host.example.test lost", inner);
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new FailingStream(failure)),
        }));

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("hidden-host", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden-host", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("socket detail", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A call that asks for an answer at once carries the preference; any other call carries none.</summary>
    [Fact]
    public async Task SendAsync_RespondAsync_CarriesThePreferHeaderOnlyWhenAsked()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.OK, "{}");
        var plain = Get();
        var asked = plain with { RespondAsync = true };

        await Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), plain, CancellationToken.None);
        await Http(handler).SendAsync(CloudflareHarness.CheckedConnection(), asked, CancellationToken.None);

        Assert.Equal(string.Empty, handler.Requests[0].Prefer);
        Assert.Equal("respond-async", handler.Requests[1].Prefer);
    }

    /// <summary>
    /// The plugin reads a 3xx answer and decides itself, so it relies on a client that does not follow redirects;
    /// the SDK contract proves that the kind of client a host hands out returns the redirect as it is.
    /// </summary>
    /// <returns>A task that finishes when the check has run.</returns>
    [Fact]
    public async Task Transport_Client_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }));
    }
}
