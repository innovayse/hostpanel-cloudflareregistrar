using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The promises of the SDK's registrar contract that a compiler cannot see, checked against a fake Cloudflare with the
/// checks the SDK ships for exactly this: repeats are safe, an unknown domain is not found, the connection test
/// answers. The checks that need an operation to succeed are run only for the operations Cloudflare has.
/// </summary>
public sealed class CloudflareRegistrarContractTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The path of the registrations of the account, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>A registration repeated three times buys the domain once and keeps the reference.</summary>
    [Fact]
    public async Task RegisterAsync_Repeated_BuysOnceAndKeepsTheReference()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarRegisterContext(
            CloudflareHarness.Connection(),
            Name,
            1,
            false,
            false,
            [],
            FakeContacts.Host());

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(Name, first.Value?.RegistrarRef);
        Assert.Single(harness.Server.Changes, request => request.RoutePath == Registrations);
    }

    /// <summary>A transfer repeated three times is started once and keeps the reference.</summary>
    [Fact]
    public async Task TransferAsync_Repeated_StartsOnceAndKeepsTheReference()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarTransferContext(
            CloudflareHarness.Connection(),
            Name,
            "AUTH-1",
            false,
            FakeContacts.Host());

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(first.Value?.RequiresPolling);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>The automatic renewal repeated three times is patched once.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_Repeated_PatchesOnce()
    {
        var harness = new CloudflareHarness();
        var registration = harness.Hold(Name);
        var context = new RegistrarFlagContext(CloudflareHarness.Connection(), CloudflareHarness.DomainOf(Name), true);

        await RegistrarContract.AssertSetAutoRenewIsIdempotentAsync(harness.Plugin, context);

        Assert.True(registration.AutoRenew);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>
    /// The lock, the privacy and the preparation of an outgoing transfer, repeated three times for a registration that
    /// is already as wanted, answer as applied every time and change nothing.
    /// </summary>
    [Fact]
    public async Task TheSwitchesAsWanted_Repeated_ChangeNothing()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Locked = false);
        var domain = CloudflareHarness.DomainOf(Name);
        var connection = CloudflareHarness.Connection();

        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(
            harness.Plugin,
            new RegistrarFlagContext(connection, domain, false));
        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(
            harness.Plugin,
            new RegistrarFlagContext(connection, domain, true));
        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDomainContext(connection, domain));

        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>Adding, updating and deleting a record repeated three times each change the zone once.</summary>
    [Fact]
    public async Task TheDnsChanges_Repeated_ChangeTheZoneOnce()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);
        harness.Server.AddRecord(Name, "TXT", "note", "\"hello\"", 600);
        var added = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 600, null);
        var updated = added with { Value = "192.0.2.2" };
        var gone = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "note", "hello", 600, null);
        var connection = CloudflareHarness.Connection();
        var domain = CloudflareHarness.DomainOf(Name);

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordContext(connection, domain, added));
        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordUpdateContext(connection, domain, added, updated));
        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordRemovalContext(connection, domain, gone));

        var stored = Assert.Single(harness.Server.ZoneOf(Name));
        Assert.Equal(new FakeRecord("rec0002", "A", "www.example.com", "192.0.2.2", 600), stored);
        Assert.Equal(3, harness.Server.Changes.Count);
    }

    /// <summary>
    /// Every operation answers not found, or not supported, for a domain the account does not hold, which is the check
    /// the SDK ships for it.
    /// </summary>
    [Fact]
    public async Task EveryOperation_OnAnUnknownDomain_IsNotFoundOrNotSupported()
    {
        var harness = new CloudflareHarness();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(
            harness.Plugin,
            CloudflareHarness.ContextOf("unknown.example.test"));
    }

    /// <summary>The connection test answers instead of throwing, for a good token and for a wrong one.</summary>
    [Fact]
    public async Task TestConnectionAsync_GoodAndWrongToken_AnswersInsteadOfThrowing()
    {
        var harness = new CloudflareHarness();
        var wrong = CloudflareHarness.Connection() with { ApiKey = "wrong-token" };

        var good = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin,
            new RegistrarTestConnectionContext(CloudflareHarness.Connection()));
        var refused = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin,
            new RegistrarTestConnectionContext(wrong));

        Assert.Equal(PanelConnectionOutcome.Connected, good.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
    }

    /// <summary>
    /// The reads that the contract asks to answer a value do so where Cloudflare has the call: the check on an order,
    /// the DNS records and the availability. The contact read has no call, so it answers not supported, which the
    /// README explains.
    /// </summary>
    [Fact]
    public async Task TheReads_OfAHeldDomain_AnswerValuesWhereCloudflareHasTheCall()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);
        harness.Server.AddRecord(Name, "A", "@", "192.0.2.1", 600);
        var context = CloudflareHarness.ContextOf(Name);

        var active = await harness.Plugin.CheckDomainActiveAsync(context, CancellationToken.None);
        var records = await harness.Plugin.GetDnsRecordsAsync(context, CancellationToken.None);
        var availability = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(context.Connection, "free.example.test"),
            CancellationToken.None);

        Assert.NotNull(active.Value);
        Assert.NotEmpty(records.Value ?? []);
        Assert.NotNull(availability.Value);
    }

    /// <summary>The DNSSEC switch off is repeated and changes the zone once.</summary>
    [Fact]
    public async Task SetDnssecAsync_Repeated_SwitchesOffOnce()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);
        harness.Server.DnssecOf(Name).Status = "active";
        var context = new RegistrarDnssecContext(CloudflareHarness.Connection(), CloudflareHarness.DomainOf(Name), []);

        var first = await RegistrarContract.AssertSetDnssecIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("disabled", harness.Server.DnssecOf(Name).Status);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>
    /// The optional reads the plugin implements answer values: the DNSSEC, the list and the suggestions.
    /// </summary>
    [Fact]
    public async Task TheOptionalReads_OfAHeldDomain_AnswerValues()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);

        await RegistrarContract.AssertOptionalReadsAnswerValuesAsync(
            harness.Plugin,
            CloudflareHarness.ContextOf(Name));

        Assert.Empty(harness.Server.Changes);
    }
}
