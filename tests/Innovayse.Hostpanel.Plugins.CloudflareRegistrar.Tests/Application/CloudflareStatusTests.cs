using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The status the Integrations page shows is the connection test of the saved account, read as a health, and it
/// reveals neither the token nor anything Cloudflare wrote.
/// </summary>
public sealed class CloudflareStatusTests
{
    /// <summary>A marker that stands for something Cloudflare wrote and the status must not repeat.</summary>
    private const string MessageMarker = "MESSAGE-MARKER-9002";

    /// <summary>Builds the configuration the host keeps the saved settings in.</summary>
    /// <param name="accountId">The saved account identifier, or null for none.</param>
    /// <param name="token">The saved token, or null for none.</param>
    /// <param name="testMode">The saved text of the switch, or null for none.</param>
    /// <returns>The configuration, with each setting under its integration key.</returns>
    private static IConfiguration Saved(string? accountId, string? token, string? testMode = null)
    {
        var prefix = "integration:" + CloudflareRegistrarPlugin.PluginId + ":";
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [prefix + CloudflareSettings.AccountIdKey] = accountId,
                [prefix + CloudflareSettings.ApiTokenKey] = token,
                [prefix + CloudflareSettings.TestModeKey] = testMode,
            })
            .Build();
    }

    /// <summary>Builds the plugin over the fake Cloudflare with the given saved settings.</summary>
    /// <param name="server">The fake Cloudflare.</param>
    /// <param name="configuration">The saved settings.</param>
    /// <returns>The plugin.</returns>
    private static CloudflareRegistrarPlugin PluginOver(FakeCloudflareServer server, IConfiguration configuration)
    {
        return new CloudflareRegistrarPlugin(
            configuration,
            new RecordingLogger<CloudflareRegistrarPlugin>(),
            new FakeTransport(server),
            CloudflareHarness.Deadline,
            new FakeTimeProvider(CloudflareHarness.Now));
    }

    /// <summary>The plugin is the optional status capability of the SDK, which the host looks for.</summary>
    [Fact]
    public void Plugin_ImplementsThePluginStatusCapability()
    {
        var harness = new CloudflareHarness();

        Assert.IsAssignableFrom<IPluginStatus>(harness.Plugin);
    }

    /// <summary>A saved account Cloudflare accepts is healthy, and only the one read of the probe is sent.</summary>
    [Fact]
    public async Task GetStatusAsync_SavedAccountIsAccepted_IsHealthy()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token);
        var plugin = PluginOver(server, Saved(CloudflareHarness.AccountId, CloudflareHarness.Token));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Null(report.Detail);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar/registrations?per_page=1",
            Assert.Single(server.Requests).PathAndQuery);
        Assert.Empty(server.Changes);
    }

    /// <summary>With the switch on, the status reads the sandbox and never the live Registrar.</summary>
    [Fact]
    public async Task GetStatusAsync_TestModeSaved_ReadsTheSandbox()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token);
        var plugin = PluginOver(server, Saved(CloudflareHarness.AccountId, CloudflareHarness.Token, "true"));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar-sandbox/registrations?per_page=1",
            Assert.Single(server.Requests).PathAndQuery);
    }

    /// <summary>A token Cloudflare refuses is unavailable, and the detail repeats no token.</summary>
    [Fact]
    public async Task GetStatusAsync_TokenIsRefused_IsUnavailableAndRevealsNothing()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token);
        var plugin = PluginOver(server, Saved(CloudflareHarness.AccountId, "wrong-token"));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.False(string.IsNullOrWhiteSpace(report.Detail));
        Assert.DoesNotContain("wrong-token", report.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Nothing saved is unavailable and nothing is sent.</summary>
    [Fact]
    public async Task GetStatusAsync_NothingSaved_IsUnavailableAndSendsNothing()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token);
        var plugin = PluginOver(server, Saved(null, null));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.False(string.IsNullOrWhiteSpace(report.Detail));
        Assert.Empty(server.Requests);
    }

    /// <summary>A Cloudflare that gives no usable answer is unavailable, and its words are not repeated.</summary>
    [Fact]
    public async Task GetStatusAsync_NoUsableAnswer_IsUnavailableAndRevealsNothing()
    {
        var server = new FakeCloudflareServer(CloudflareHarness.AccountId, CloudflareHarness.Token)
        {
            Interceptor = _ => ScriptedHandler.Reply(HttpStatusCode.InternalServerError, MessageMarker),
        };
        var plugin = PluginOver(server, Saved(CloudflareHarness.AccountId, CloudflareHarness.Token));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(MessageMarker, report.ToString(), StringComparison.Ordinal);
    }
}
