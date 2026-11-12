using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The live Registrar and the sandbox never mix: the test mode decides, every call follows it, and the endpoint is the
/// same fixed host in both.
/// </summary>
public sealed class CloudflareEnvironmentTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The part of the path that names the live Registrar.</summary>
    private const string Live = "/registrar/";

    /// <summary>The part of the path that names the sandbox.</summary>
    private const string Sandbox = "/registrar-sandbox/";

    /// <summary>Tells whether the path of a request holds a part.</summary>
    /// <param name="request">The request.</param>
    /// <param name="part">The part of the path.</param>
    /// <returns>True when the path and query hold the part.</returns>
    private static bool InPath(RecordedRequest request, string part)
    {
        return request.PathAndQuery.Contains(part, StringComparison.Ordinal);
    }

    /// <summary>Runs every operation that can be sent in a mode, against a harness that holds one domain.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>A task that completes when every operation was run.</returns>
    private static async Task RunEverythingAsync(CloudflareHarness harness, bool testMode)
    {
        var connection = CloudflareHarness.Connection(testMode);
        var domain = CloudflareHarness.DomainOf(Name);
        var context = new RegistrarDomainContext(connection, domain);
        var ct = CancellationToken.None;
        await harness.Plugin.CheckAvailabilityAsync(new RegistrarAvailabilityContext(connection, "free.com"), ct);
        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, "new.com", 1, true, false, [], FakeContacts.Host()),
            ct);
        await harness.Plugin.TransferAsync(
            new RegistrarTransferContext(connection, "moved.com", "CODE-1", false, FakeContacts.Host()),
            ct);
        await harness.Plugin.CheckDomainActiveAsync(context, ct);
        await harness.Plugin.SetAutoRenewAsync(new RegistrarFlagContext(connection, domain, true), ct);
        await harness.Plugin.SetRegistrarLockAsync(new RegistrarFlagContext(connection, domain, true), ct);
        await harness.Plugin.SetWhoisPrivacyAsync(new RegistrarFlagContext(connection, domain, true), ct);
        await harness.Plugin.InitiateOutgoingTransferAsync(context, ct);
        await harness.Plugin.RenewAsync(new RegistrarRenewContext(connection, domain, 1, null), ct);
        await harness.Plugin.GetDnsRecordsAsync(context, ct);
        await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(connection), ct);
    }

    /// <summary>With the test mode off, no call goes to the sandbox and Registrar calls go to the live path.</summary>
    [Fact]
    public async Task Operations_TestModeOff_NeverReachTheSandbox()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);

        await RunEverythingAsync(harness, false);

        Assert.NotEmpty(harness.Server.Requests);
        Assert.DoesNotContain(harness.Server.Requests, request => InPath(request, Sandbox));
        Assert.Contains(harness.Server.Requests, request => InPath(request, Live));
    }

    /// <summary>
    /// With the test mode on, no call goes to the live Registrar and none to the zone API, which has no sandbox; the
    /// transfer is not sent either.
    /// </summary>
    [Fact]
    public async Task Operations_TestModeOn_NeverReachTheLiveRegistrarNorTheZones()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);

        await RunEverythingAsync(harness, true);

        Assert.NotEmpty(harness.Server.Requests);
        Assert.DoesNotContain(harness.Server.Requests, request => InPath(request, Live));
        Assert.DoesNotContain(harness.Server.Requests, request => InPath(request, "/zones"));
        Assert.DoesNotContain(harness.Server.Requests, request => InPath(request, "transfer"));
        Assert.All(harness.Server.Requests, request => Assert.True(InPath(request, Sandbox)));
    }

    /// <summary>In both modes every request goes to the one host, over https on port 443.</summary>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Operations_EitherMode_GoToTheFixedHost(bool testMode)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);

        await RunEverythingAsync(harness, testMode);

        Assert.All(
            harness.Server.Requests,
            request =>
            {
                Assert.Equal("https", request.Scheme);
                Assert.Equal("api.cloudflare.com", request.Host);
                Assert.Equal(443, request.Port);
            });
    }

    /// <summary>A saved address of another host is refused whatever the mode, and nothing is sent.</summary>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Operations_AddressOfAnotherHost_AreRefusedAndSendNothing(bool testMode)
    {
        var harness = new CloudflareHarness();
        var connection = CloudflareHarness.Connection(testMode) with { ApiUrl = "https://api.evil.example" };

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, Name),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A saved address of the API itself is accepted but never used to build a call: the endpoint stays the fixed one.
    /// </summary>
    [Fact]
    public async Task Operations_AddressOfTheApi_IsAcceptedAndTheEndpointStaysFixed()
    {
        var harness = new CloudflareHarness();
        var connection = CloudflareHarness.Connection() with { ApiUrl = "https://api.cloudflare.com/client/v4/" };

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, Name),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("api.cloudflare.com", Assert.Single(harness.Server.Requests).Host);
    }
}
