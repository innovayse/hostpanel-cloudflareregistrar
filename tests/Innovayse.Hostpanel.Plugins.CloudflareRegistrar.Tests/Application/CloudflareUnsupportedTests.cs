using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The operations the Registrar API has no call for: a domain the account holds gets the answer not supported after one
/// read, a domain it does not hold gets not found, and nothing is ever changed.
/// </summary>
public sealed class CloudflareUnsupportedTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Runs every operation the API has no call for against one domain.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The outcome of each operation, by name.</returns>
    private static async Task<Dictionary<string, PanelOperationOutcome>> RunAllAsync(
        CloudflareHarness harness,
        string name)
    {
        var connection = CloudflareHarness.Connection();
        var domain = CloudflareHarness.DomainOf(name);
        var context = new RegistrarDomainContext(connection, domain);
        var ct = CancellationToken.None;
        return new Dictionary<string, PanelOperationOutcome>
        {
            ["Renew"] = (await harness.Plugin.RenewAsync(
                new RegistrarRenewContext(connection, domain, 1, null),
                ct)).Outcome,
            ["CancelTransfer"] = (await harness.Plugin.CancelTransferAsync(context, ct)).Outcome,
            ["GetEppCode"] = (await harness.Plugin.GetEppCodeAsync(context, ct)).Outcome,
            ["SetNameservers"] = (await harness.Plugin.SetNameserversAsync(
                new RegistrarNameserversContext(connection, domain, ["ns1.example.net", "ns2.example.net"]),
                ct)).Outcome,
            ["GetContact"] = (await harness.Plugin.GetContactAsync(context, ct)).Outcome,
            ["SetContact"] = (await harness.Plugin.SetContactAsync(
                new RegistrarContactContext(connection, domain, FakeContacts.Host()),
                ct)).Outcome,
        };
    }

    /// <summary>For a domain the account holds, each is not supported and only the registration is read.</summary>
    [Fact]
    public async Task EveryOperationWithoutACall_OnAHeldDomain_IsNotSupportedAfterOneRead()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var outcomes = await RunAllAsync(harness, Name);

        Assert.Equal(6, outcomes.Count);
        Assert.All(outcomes, pair => Assert.Equal(PanelOperationOutcome.NotSupported, pair.Value));
        Assert.Equal(6, harness.Server.Requests.Count);
        Assert.All(harness.Server.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>For a domain the account does not hold, each of them is not found, as the SDK contract asks.</summary>
    [Fact]
    public async Task EveryOperationWithoutACall_OnAnUnknownDomain_IsNotFound()
    {
        var harness = new CloudflareHarness();

        var outcomes = await RunAllAsync(harness, "unknown.com");

        Assert.All(outcomes, pair => Assert.Equal(PanelOperationOutcome.NotFound, pair.Value));
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>For an account that is not configured, each is refused for access and sends nothing.</summary>
    [Fact]
    public async Task EveryOperationWithoutACall_OnAnUnconfiguredAccount_IsRefusedAndSendsNothing()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarDomainContext(
            CloudflareHarness.Connection() with { ApiKey = null },
            CloudflareHarness.DomainOf(Name));

        var renew = await harness.Plugin.RenewAsync(
            new RegistrarRenewContext(context.Connection, context.Domain, 1, null),
            CancellationToken.None);
        var contact = await harness.Plugin.GetContactAsync(context, CancellationToken.None);
        var servers = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(context.Connection, context.Domain, []),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, renew.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, contact.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, servers.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The price list is not supported for any account: the API gives a price for one name at a time in a check and has
    /// no list of the extensions with prices. Nothing is sent.
    /// </summary>
    [Fact]
    public async Task GetTldPricingAsync_AnyAccount_IsNotSupportedAndSendsNothing()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(CloudflareHarness.Connection()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }
}
