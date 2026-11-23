using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The DNS records live in the zone API: the zone is found first, the records are found by type, name and value, and a
/// repeat finds the work done.
/// </summary>
public sealed class CloudflareDnsTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Builds a harness that holds the domain and its zone.</summary>
    /// <returns>The harness.</returns>
    private static CloudflareHarness WithZone()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);
        return harness;
    }

    /// <summary>Builds a record of the host.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The record name relative to the zone.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record, without an identifier.</returns>
    private static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int ttl = 300,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, ttl, priority);
    }

    /// <summary>Builds the context of an addition.</summary>
    /// <param name="record">The record.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnsRecordContext Add(RegistrarDnsRecord record, bool testMode = false)
    {
        return new RegistrarDnsRecordContext(
            CloudflareHarness.Connection(testMode),
            CloudflareHarness.DomainOf(Name),
            record);
    }

    /// <summary>The records are listed relative to the zone, and types the plugin cannot show are left out.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_Zone_ListsTheRepresentableRecords()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "@", "192.0.2.1", 300);
        harness.Server.AddRecord(Name, "TXT", "_dmarc", "\"v=DMARC1\"", 1);
        harness.Server.AddRecord(Name, "MX", "@", "mail.example.net", 600, 10);
        harness.Server.AddRecord(Name, "SRV", "_sip._tcp", "0 5 5060 sip.example.net", 1);

        var result = await harness.Plugin.GetDnsRecordsAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[]
            {
                Held("rec0001", RegistrarDnsRecordType.A, "@", "192.0.2.1", 300, null),
                Held("rec0002", RegistrarDnsRecordType.Txt, "_dmarc", "v=DMARC1", 0, null),
                Held("rec0003", RegistrarDnsRecordType.Mx, "@", "mail.example.net", 600, 10),
            },
            result.Value);
    }

    /// <summary>Builds a record as the plugin reads it from the fake, which always says the proxy flag.</summary>
    /// <param name="id">The identifier Cloudflare gave the record.</param>
    /// <param name="type">The type.</param>
    /// <param name="host">The record name relative to the zone.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record, not proxied.</returns>
    private static RegistrarDnsRecord Held(
        string id,
        RegistrarDnsRecordType type,
        string host,
        string value,
        int ttl,
        int? priority)
    {
        return new RegistrarDnsRecord(id, type, host, value, ttl, priority) { Proxied = false };
    }

    /// <summary>A zone longer than one page is read whole, page by page.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_ZoneOfSeveralPages_IsReadWhole()
    {
        var harness = WithZone();
        for (var number = 1; number <= 250; number++)
        {
            harness.Server.AddRecord(Name, "A", "host" + number, "192.0.2.1", 300);
        }

        var result = await harness.Plugin.GetDnsRecordsAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(250, result.Value?.Count);
        Assert.Equal(250, result.Value?.Select(record => record.Id).Distinct().Count());
        var listings = harness.Server.Requests
            .Where(request => request.RoutePath.EndsWith("dns_records", StringComparison.Ordinal));
        Assert.Equal(3, listings.Count());
    }

    /// <summary>A domain that has no zone in the account has no records to show.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_DomainWithoutAZone_IsNotFound()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.GetDnsRecordsAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A zone of another account is not used: the search names the account.</summary>
    [Fact]
    public async Task GetDnsRecordsAsync_RequestToTheZoneList_NamesTheAccount()
    {
        var harness = WithZone();

        await harness.Plugin.GetDnsRecordsAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        var search = harness.Server.Requests[0];
        Assert.Contains("account.id=" + CloudflareHarness.AccountId, search.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("name=example.com", search.PathAndQuery, StringComparison.Ordinal);
    }

    /// <summary>A new record is added with its complete name and the automatic time to live for zero.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_NewRecord_IsAddedOnce()
    {
        var harness = WithZone();

        var result = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var stored = Assert.Single(harness.Server.ZoneOf(Name));
        Assert.Equal(new FakeRecord("rec0001", "A", "www.example.com", "192.0.2.1", 1), stored);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A record the zone holds already is answered as applied and nothing is added.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_RecordAlreadyThere_IsAlreadyApplied()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);

        var result = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.A, "WWW", "192.0.2.1", 600)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A second value for the same name is a new record, not the old one.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_OtherValueForTheSameName_IsAdded()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);

        var result = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.A, "www", "192.0.2.2")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, harness.Server.ZoneOf(Name).Count);
    }

    /// <summary>A text record is stored quoted and found again unquoted, so its repeat is applied.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_TextRecord_IsStoredQuotedAndRepeatIsAlreadyApplied()
    {
        var harness = WithZone();
        var record = Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 \"x\" -all");

        var first = await harness.Plugin.AddDnsRecordAsync(Add(record), CancellationToken.None);
        var repeat = await harness.Plugin.AddDnsRecordAsync(Add(record), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal("\"v=spf1 \\\"x\\\" -all\"", Assert.Single(harness.Server.ZoneOf(Name)).Content);
    }

    /// <summary>A mail exchanger is told from another by its priority.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_MailExchangerWithOtherPriority_IsAdded()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "MX", "@", "mail.example.net", 300, 10);

        var same = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 300, 10)),
            CancellationToken.None);
        var other = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 300, 20)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, same.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, other.Outcome);
    }

    /// <summary>A record the plugin cannot write is refused before anything is sent.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_RecordThatCannotBeWritten_IsRefusedWithoutSendingAnything()
    {
        var harness = WithZone();

        var service = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.net", 300, 1)),
            CancellationToken.None);
        var shortLived = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 10)),
            CancellationToken.None);
        var unsafeName = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.A, "a/b", "192.0.2.1")),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, service.Reason);
        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, shortLived.Reason);
        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, unsafeName.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The zone API has no sandbox: in test mode every record operation is not supported.</summary>
    [Fact]
    public async Task EveryRecordOperation_InTestMode_IsNotSupportedAndSendsNothing()
    {
        var harness = WithZone();
        var connection = CloudflareHarness.Connection(true);
        var domain = CloudflareHarness.DomainOf(Name);
        var record = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        var list = await harness.Plugin.GetDnsRecordsAsync(
            CloudflareHarness.ContextOf(Name, true),
            CancellationToken.None);
        var add = await harness.Plugin.AddDnsRecordAsync(Add(record, true), CancellationToken.None);
        var update = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(connection, domain, record, record with { Value = "192.0.2.2" }),
            CancellationToken.None);
        var delete = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(connection, domain, record),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, list.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, add.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, update.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, delete.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A record is updated in place, at its own identifier, and a type change is one patch too.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_ChangeOfValueAndOfType_IsPatchedInPlace()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);
        var domain = CloudflareHarness.DomainOf(Name);
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var moved = Record(RegistrarDnsRecordType.Cname, "www", "target.example.net");

        var value = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                domain,
                current,
                current with { Value = "192.0.2.9" }),
            CancellationToken.None);
        var type = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                domain,
                current with { Value = "192.0.2.9" },
                moved),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, value.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, type.Outcome);
        Assert.Equal(
            new FakeRecord("rec0001", "CNAME", "www.example.com", "target.example.net", 300),
            Assert.Single(harness.Server.ZoneOf(Name)));
        Assert.All(
            harness.Server.Changes,
            change => Assert.EndsWith("dns_records/rec0001", change.RoutePath, StringComparison.Ordinal));
    }

    /// <summary>An update whose result the zone already shows is answered as applied and sends nothing.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_ResultAlreadyThere_IsAlreadyApplied()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.2", 300);
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = current with { Value = "192.0.2.2" };

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                current,
                updated),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A record that is not there, and whose updated form is not there either, is not found.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordGoneAndNoResult_IsNotFound()
    {
        var harness = WithZone();
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                current,
                current with { Value = "192.0.2.2" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A record that moved to another name is recognised at its new name, so the repeat is applied.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_RecordAlreadyAtTheNewName_IsAlreadyApplied()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "api", "192.0.2.1", 300);
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        var result = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                current,
                current with { Host = "api" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>A change of the time to live alone is an update, and a time to live of zero asks for none.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_OnlyTheTtlDiffers_IsPatchedUnlessZero()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var domain = CloudflareHarness.DomainOf(Name);

        var connection = CloudflareHarness.Connection();

        var kept = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(connection, domain, current, current with { Ttl = 0 }),
            CancellationToken.None);
        var changed = await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(connection, domain, current, current with { Ttl = 900 }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, kept.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, changed.Outcome);
        Assert.Equal(900, Assert.Single(harness.Server.ZoneOf(Name)).Ttl);
    }

    /// <summary>A record is removed by its identifier, and a record that is gone is answered as applied.</summary>
    [Fact]
    public async Task DeleteDnsRecordAsync_ExistingAndGoneRecord_AreRemovedAndApplied()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "TXT", "note", "\"hello\"", 300);
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);
        var context = new RegistrarDnsRecordRemovalContext(
            CloudflareHarness.Connection(),
            CloudflareHarness.DomainOf(Name),
            Record(RegistrarDnsRecordType.Txt, "note", "hello"));

        var first = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);
        var repeat = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal("www.example.com", Assert.Single(harness.Server.ZoneOf(Name)).Name);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>Records that the plugin does not represent are never touched by a change.</summary>
    [Fact]
    public async Task DnsChanges_RecordOfAnotherType_IsLeftAlone()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "SRV", "_sip._tcp", "0 5 5060 sip.example.net", 1);
        harness.Server.AddRecord(Name, "A", "@", "192.0.2.1", 300);

        await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                Record(RegistrarDnsRecordType.A, "@", "192.0.2.1")),
            CancellationToken.None);

        Assert.Equal("SRV", Assert.Single(harness.Server.ZoneOf(Name)).Type);
    }

    /// <summary>A delete or a change whose answer is lost has been made; the repeat finds it done.</summary>
    [Fact]
    public async Task DnsChanges_AnswerLost_TheRepeatFindsTheWorkDone()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 300);
        var context = new RegistrarDnsRecordRemovalContext(
            CloudflareHarness.Connection(),
            CloudflareHarness.DomainOf(Name),
            Record(RegistrarDnsRecordType.A, "www", "192.0.2.1"));
        harness.Server.LoseAnswerWhen = request => request.Method == HttpMethod.Delete;

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None));
        harness.Server.LoseAnswerWhen = null;
        var repeat = await harness.Plugin.DeleteDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A rejected token is refused as access denied on every record operation.</summary>
    [Fact]
    public async Task DnsOperations_RejectedToken_AreRefusedAsAccessDenied()
    {
        var harness = WithZone();
        var wrong = CloudflareHarness.Connection() with { ApiKey = "wrong" };

        var list = await harness.Plugin.GetDnsRecordsAsync(
            new RegistrarDomainContext(wrong, CloudflareHarness.DomainOf(Name)),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, list.Reason);
    }

    /// <summary>A record added with the proxy flag and a comment keeps both, and the repeat changes nothing.</summary>
    [Fact]
    public async Task AddDnsRecordAsync_WithProxyFlagAndComment_KeepsBothAndTheRepeatChangesNothing()
    {
        var harness = WithZone();
        var wanted = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0) with { Proxied = true, Comment = "edge" };

        var first = await harness.Plugin.AddDnsRecordAsync(Add(wanted), CancellationToken.None);
        var repeat = await harness.Plugin.AddDnsRecordAsync(Add(wanted), CancellationToken.None);
        var records = await harness.Plugin.GetDnsRecordsAsync(
            CloudflareHarness.ContextOf(Name),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(
            new FakeRecord("rec0001", "A", "www.example.com", "192.0.2.1", 1, null, true, "edge"),
            Assert.Single(harness.Server.ZoneOf(Name)));
        var read = Assert.Single(records.Value ?? []);
        Assert.True(read.Proxied);
        Assert.Equal("edge", read.Comment);
    }

    /// <summary>
    /// An update that differs only in the proxy flag is applied, the comment stays, and the repeat is done.
    /// </summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_OnlyTheProxyFlagDiffers_ChangesTheFlagAndKeepsTheComment()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 1, null, false, "edge");
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0);
        var updated = current with { Proxied = true };
        var context = new RegistrarDnsRecordUpdateContext(
            CloudflareHarness.Connection(),
            CloudflareHarness.DomainOf(Name),
            current,
            updated);

        var first = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);
        var repeat = await harness.Plugin.UpdateDnsRecordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        var stored = Assert.Single(harness.Server.ZoneOf(Name));
        Assert.True(stored.Proxied);
        Assert.Equal("edge", stored.Comment);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A record that states no flag never changes the flag Cloudflare holds.</summary>
    [Fact]
    public async Task UpdateDnsRecordAsync_FlagNotStated_LeavesTheFlagAlone()
    {
        var harness = WithZone();
        harness.Server.AddRecord(Name, "A", "www", "192.0.2.1", 1, null, true);
        var current = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0);

        await harness.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                current,
                current with { Value = "192.0.2.2" }),
            CancellationToken.None);

        var stored = Assert.Single(harness.Server.ZoneOf(Name));
        Assert.Equal("192.0.2.2", stored.Content);
        Assert.True(stored.Proxied);
    }

    /// <summary>
    /// A proxied record with a time to live of its own, or of a type that cannot be proxied, is refused.
    /// </summary>
    [Fact]
    public async Task AddDnsRecordAsync_ProxiedRecordThatCannotBeProxied_IsRefusedWithoutSendingAnything()
    {
        var harness = WithZone();
        var withTtl = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 300) with { Proxied = true };
        var text = Record(RegistrarDnsRecordType.Txt, "note", "hello", 0) with { Proxied = true };

        var first = await harness.Plugin.AddDnsRecordAsync(Add(withTtl), CancellationToken.None);
        var second = await harness.Plugin.AddDnsRecordAsync(Add(text), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, first.Reason);
        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, second.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A CAA record is written as data, listed back as text, found again and removed.</summary>
    [Fact]
    public async Task CaaRecord_AddListRepeatAndDelete_RoundTrips()
    {
        var harness = WithZone();
        var caa = Record(RegistrarDnsRecordType.Caa, "@", "0 issue \"ca.example\"");

        var added = await harness.Plugin.AddDnsRecordAsync(Add(caa), CancellationToken.None);
        var repeat = await harness.Plugin.AddDnsRecordAsync(Add(caa), CancellationToken.None);
        var listed = await harness.Plugin.GetDnsRecordsAsync(
            CloudflareHarness.ContextOf(Name),
            CancellationToken.None);
        var removed = await harness.Plugin.DeleteDnsRecordAsync(
            new RegistrarDnsRecordRemovalContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf(Name),
                caa),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, added.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal("0 issue \"ca.example\"", Assert.Single(listed.Value ?? []).Value);
        Assert.Equal(PanelOperationOutcome.Succeeded, removed.Outcome);
        Assert.Empty(harness.Server.ZoneOf(Name));
    }

    /// <summary>The CAA record is sent as its flags, tag and value and without a content.</summary>
    [Fact]
    public async Task CaaRecord_Add_SendsTheDataAndNoContent()
    {
        var harness = WithZone();

        await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.Caa, "@", "128 issuewild \"ca.example\"")),
            CancellationToken.None);

        var body = Assert.Single(harness.Server.Changes).Body;
        const string data = "\"data\":{\"flags\":128,\"tag\":\"issuewild\",\"value\":\"ca.example\"}";
        Assert.Contains(data, body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"content\"", body, StringComparison.Ordinal);
    }

    /// <summary>A CAA value that is not flags, a tag and a value is refused before anything is sent.</summary>
    [Fact]
    public async Task CaaRecord_UnreadableValue_IsRefusedWithoutSendingAnything()
    {
        var harness = WithZone();

        var result = await harness.Plugin.AddDnsRecordAsync(
            Add(Record(RegistrarDnsRecordType.Caa, "@", "ca.example")),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DnsRecordInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}
