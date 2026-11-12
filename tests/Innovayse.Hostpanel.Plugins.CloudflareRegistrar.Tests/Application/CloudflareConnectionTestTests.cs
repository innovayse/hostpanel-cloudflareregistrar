using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>The connection test answers instead of throwing, and says why in the outcome and the log.</summary>
public sealed class CloudflareConnectionTestTests
{
    /// <summary>A marker that stands for something an exception message might carry and the log must not.</summary>
    private const string MessageMarker = "MESSAGE-MARKER-9001";

    /// <summary>The address of the first registration, which the test reads, below the path of the API.</summary>
    private const string ProbePath = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations?per_page=1";

    /// <summary>Builds the context of a test of the account of the harness.</summary>
    /// <returns>The context.</returns>
    private static RegistrarTestConnectionContext Test()
    {
        return new RegistrarTestConnectionContext(CloudflareHarness.Connection());
    }

    /// <summary>Builds a plugin over a handler the test scripted.</summary>
    /// <param name="handler">The handler.</param>
    /// <param name="logger">The logger the plugin writes to.</param>
    /// <param name="time">The clock of the plugin, which the deadline of a call runs on.</param>
    /// <returns>The plugin.</returns>
    private static CloudflareRegistrarPlugin PluginOver(
        ScriptedHandler handler,
        RecordingLogger<CloudflareRegistrarPlugin> logger,
        FakeTimeProvider time)
    {
        return new CloudflareRegistrarPlugin(
            new ConfigurationBuilder().Build(),
            logger,
            new FakeTransport(handler),
            CloudflareHarness.Deadline,
            time);
    }

    /// <summary>A token Cloudflare accepts is connected, and the version and the count are not made up.</summary>
    [Fact]
    public async Task TestConnectionAsync_GoodToken_IsConnectedWithNoMadeUpFigures()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
        Assert.Equal("/client/v4/" + ProbePath, Assert.Single(harness.Server.Requests).PathAndQuery);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A token Cloudflare refuses is an authentication failure, logged by status only.</summary>
    [Fact]
    public async Task TestConnectionAsync_WrongToken_IsAuthenticationFailed()
    {
        var harness = new CloudflareHarness();
        var wrong = CloudflareHarness.Connection() with { ApiKey = "wrong-token" };
        var context = new RegistrarTestConnectionContext(wrong);

        var result = await harness.Plugin.TestConnectionAsync(context, CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        var line = Assert.Single(harness.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("ListRegistrations", line, StringComparison.Ordinal);
        Assert.Contains("401", line, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-token", line, StringComparison.Ordinal);
    }

    /// <summary>A token that is not allowed to use the Registrar is an authentication failure too.</summary>
    [Fact]
    public async Task TestConnectionAsync_Forbidden_IsAuthenticationFailed()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.Forbidden,
            "{\"success\":false,\"errors\":[{\"code\":10000,\"message\":\"" + MessageMarker + "\"}]}");

        var result = await harness.Plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>Rate limiting, a server error and a redirect are an unreachable Cloudflare, not an exception.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task TestConnectionAsync_NoUsableAnswer_IsUnreachableAndNeverThrows(HttpStatusCode status)
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(status, MessageMarker);

        var result = await harness.Plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(MessageMarker, entry.Message, StringComparison.Ordinal));
    }

    /// <summary>An answer that is not a list of registrations is an unreachable Cloudflare too.</summary>
    [Fact]
    public async Task TestConnectionAsync_AnswerThatIsNotCloudflares_IsUnreachable()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(HttpStatusCode.OK, MessageMarker);

        var result = await harness.Plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A transport failure is unreachable, and only the kind of the failure is logged.</summary>
    [Fact]
    public async Task TestConnectionAsync_TransportFailure_IsUnreachableAndOnlyTheKindIsLogged()
    {
        var logger = new RecordingLogger<CloudflareRegistrarPlugin>();
        var handler = new ScriptedHandler((_, _) => throw new HttpRequestException(MessageMarker));
        var plugin = PluginOver(handler, logger, new FakeTimeProvider(CloudflareHarness.Now));

        var result = await plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        var line = Assert.Single(logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("Unreachable", line, StringComparison.Ordinal);
        Assert.DoesNotContain(MessageMarker, line, StringComparison.Ordinal);
    }

    /// <summary>An answer that breaks off while its body is read is unreachable, and the plugin never throws.</summary>
    [Fact]
    public async Task TestConnectionAsync_BodyThatBreaksOff_IsUnreachable()
    {
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new FailingStream(new IOException(MessageMarker))),
        }));
        var logger = new RecordingLogger<CloudflareRegistrarPlugin>();
        var plugin = PluginOver(handler, logger, new FakeTimeProvider(CloudflareHarness.Now));

        var result = await plugin.TestConnectionAsync(Test(), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        var line = Assert.Single(logger.MessagesAt(LogLevel.Warning));
        Assert.DoesNotContain(MessageMarker, line, StringComparison.Ordinal);
    }

    /// <summary>A Cloudflare that does not answer before the deadline is unreachable.</summary>
    [Fact]
    public async Task TestConnectionAsync_NoAnswerBeforeTheDeadline_IsUnreachable()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        var time = new FakeTimeProvider(CloudflareHarness.Now);
        var plugin = PluginOver(handler, new RecordingLogger<CloudflareRegistrarPlugin>(), time);

        var pending = plugin.TestConnectionAsync(Test(), CancellationToken.None);
        time.Advance(CloudflareHarness.Deadline);
        var result = await pending;

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A caller that cancels gets a cancellation, which is not the answer the test exists to give.</summary>
    [Fact]
    public async Task TestConnectionAsync_CallerCancels_Throws()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        var plugin = PluginOver(
            handler,
            new RecordingLogger<CloudflareRegistrarPlugin>(),
            new FakeTimeProvider(CloudflareHarness.Now));
        using var source = new CancellationTokenSource();
        var pending = plugin.TestConnectionAsync(Test(), source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>An account without an identifier or a token is not configured, and nothing is sent.</summary>
    [Fact]
    public async Task TestConnectionAsync_AccountWithoutIdentifierOrToken_IsNotConfiguredAndSendsNothing()
    {
        var harness = new CloudflareHarness();

        var noAccount = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(CloudflareHarness.Connection() with { AccountName = null }),
            CancellationToken.None);
        var noToken = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(CloudflareHarness.Connection() with { ApiKey = " " }),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, noAccount.Outcome);
        Assert.Equal(PanelConnectionOutcome.NotConfigured, noToken.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A saved address other than the API is not configured, and nothing is sent.</summary>
    [Fact]
    public async Task TestConnectionAsync_AddressOfAnotherHost_IsNotConfiguredAndSendsNothing()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(CloudflareHarness.Connection() with { ApiUrl = "https://evil.example" }),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>In test mode the test reads the sandbox and never the live Registrar.</summary>
    [Fact]
    public async Task TestConnectionAsync_TestMode_ReadsTheSandbox()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(CloudflareHarness.Connection(true)),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar-sandbox/registrations?per_page=1",
            Assert.Single(harness.Server.Requests).PathAndQuery);
    }
}
