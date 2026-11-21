using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The calls that read: the address and query each one builds, and how the answer is understood.</summary>
public sealed class CloudflareApiClientReadTests
{
    /// <summary>The path of the registrations of the account in production, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>The registration as Cloudflare writes it, with a member the plugin does not read.</summary>
    private const string RegistrationBody =
        "{\"success\":true,\"errors\":[],\"messages\":[],\"result\":{\"domain_name\":\"example.com\","
        + "\"status\":\"active\",\"created_at\":\"2026-01-01T00:00:00Z\",\"expires_at\":\"2027-03-04T05:06:07Z\","
        + "\"auto_renew\":true,\"privacy_mode\":\"redaction\",\"locked\":false}}";

    /// <summary>The zone and the record the tests read, as Cloudflare writes them.</summary>
    private const string ZoneId = "zone0001";

    /// <summary>The registration is read from its own address and every member the plugin uses is understood.</summary>
    [Fact]
    public async Task GetRegistrationAsync_Registration_IsReadFromItsAddressAndUnderstood()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RegistrationBody);

        var reply = await rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/client/v4/" + Registrations + "/example.com", request.PathAndQuery);
        Assert.Null(reply.Refusal);
        var info = reply.Value;
        Assert.Equal(CloudflareDomainStatus.Active, info.Status);
        Assert.Equal(new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero), info.ExpiresAt);
        Assert.True(info.AutoRenew);
        Assert.True(info.Privacy);
        Assert.False(info.Locked);
    }

    /// <summary>In test mode the same read goes to the sandbox path and nowhere else.</summary>
    [Fact]
    public async Task GetRegistrationAsync_TestMode_GoesToTheSandboxPath()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RegistrationBody);

        var sandbox = CloudflareHarness.CheckedConnection(true);

        await rig.Client.GetRegistrationAsync(sandbox, rig.Domain, CancellationToken.None);

        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar-sandbox/registrations/example.com",
            rig.OnlyRequest().PathAndQuery);
    }

    /// <summary>A 404 on the read of one registration means the account does not hold the domain.</summary>
    [Fact]
    public async Task GetRegistrationAsync_NotFound_IsAbsence()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.NotFound,
            "{\"success\":false,\"errors\":[{\"code\":10000,\"message\":\"Domain not found\"}],\"result\":null}");

        var reply = await rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.NotFound, reply.Refusal);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>A registration for another domain, or one not in the documented shape, is not trusted.</summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("{\"success\":true,\"result\":null}")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("{\"success\":true,\"result\":{\"domain_name\":\"other.com\",\"status\":\"active\",\"auto_renew\":true,"
        + "\"privacy_mode\":\"off\",\"locked\":true,\"expires_at\":\"2027-01-01T00:00:00Z\"}}")]
    [InlineData("{\"success\":true,\"result\":{\"domain_name\":\"example.com\",\"status\":\"mystery\","
        + "\"auto_renew\":true,\"privacy_mode\":\"off\",\"locked\":true,\"expires_at\":\"2027-01-01T00:00:00Z\"}}")]
    public async Task GetRegistrationAsync_AnswerNotTrusted_Throws(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>A success status that the documentation does not give for the call is not trusted either.</summary>
    [Fact]
    public async Task GetRegistrationAsync_UndocumentedSuccessStatus_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Accepted, RegistrationBody);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRegistrationAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains("HTTP 202", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>The check posts the one name and understands the answer.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_Name_IsPostedAndTheAnswerUnderstood()
    {
        var body = "{\"success\":true,\"result\":{\"domains\":[{\"name\":\"example.com\",\"registrable\":true,"
            + "\"tier\":\"standard\",\"pricing\":{\"currency\":\"USD\",\"registration_cost\":\"8.57\","
            + "\"renewal_cost\":\"8.57\"}}]}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.CheckAvailabilityAsync(rig.Connection, rig.Domain, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar/domain-check",
            request.PathAndQuery);
        Assert.Equal("{\"domains\":[\"example.com\"]}", request.Body);
        Assert.True(reply.Value.IsRegistrable);
    }

    /// <summary>The transfer check posts the name and the code in base64, and understands the reasons.</summary>
    [Fact]
    public async Task CheckTransferAsync_NameAndCode_ArePostedAndTheReasonsUnderstood()
    {
        var body = "{\"success\":true,\"result\":{\"domains\":{\"example.com\":{\"name\":\"example.com\","
            + "\"transferable\":false,\"reasons\":[{\"code\":\"domain_locked\"}]}}}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.CheckTransferAsync(
            rig.Connection,
            rig.Domain,
            "AUTH-CODE-1234",
            CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar/domain-transfer-check",
            request.PathAndQuery);
        Assert.Equal(
            "{\"domains\":[{\"domain_name\":\"example.com\",\"auth_code\":\"QVVUSC1DT0RFLTEyMzQ=\"}]}",
            request.Body);
        Assert.Equal(new[] { CloudflareTransferReason.DomainLocked }, reply.Value.Reasons);
    }

    /// <summary>The zone is searched by the name and the account, and found.</summary>
    [Fact]
    public async Task GetZoneAsync_Domain_IsSearchedByNameAndAccount()
    {
        var body = "{\"success\":true,\"result\":[{\"id\":\"" + ZoneId + "\",\"name\":\"example.com\","
            + "\"status\":\"active\"}],\"result_info\":{\"page\":1,\"per_page\":20,\"count\":1,\"total_count\":1,"
            + "\"total_pages\":1}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.GetZoneAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(
            "/client/v4/zones?name=example.com&account.id=" + CloudflareHarness.AccountId,
            rig.OnlyRequest().PathAndQuery);
        Assert.Equal(new CloudflareZone(ZoneId, rig.Domain), reply.Value);
    }

    /// <summary>A search that finds no zone for the domain is a domain without a zone, not an error.</summary>
    [Fact]
    public async Task GetZoneAsync_NoZone_IsNotFound()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK, "{\"success\":true,\"result\":[],\"result_info\":{\"total_pages\":0}}");

        var reply = await rig.Client.GetZoneAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.NotFound, reply.Refusal);
    }

    /// <summary>The first registration is read with a page size of one to see whether the token is accepted.</summary>
    [Fact]
    public async Task ProbeAsync_Account_ReadsOneRegistration()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK, "{\"success\":true,\"result\":[],\"result_info\":{\"cursor\":\"\"}}");

        var reply = await rig.Client.ProbeAsync(rig.Connection, CancellationToken.None);

        Assert.Null(reply.Refusal);
        Assert.Equal("/client/v4/" + Registrations + "?per_page=1", rig.OnlyRequest().PathAndQuery);
    }

    /// <summary>A list that is not a list is not trusted.</summary>
    [Fact]
    public async Task ProbeAsync_NotAList_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "not json");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.ProbeAsync(rig.Connection, CancellationToken.None));
    }

    /// <summary>
    /// The probe only checks that the token is accepted, so a registration with a status the documentation does not
    /// list does not fail a valid token, while the list of domains still refuses to read that row.
    /// </summary>
    [Fact]
    public async Task ProbeAsync_RegistrationWithAnUnknownStatus_IsStillAccepted()
    {
        var body = "{\"success\":true,\"result\":[{\"domain_name\":\"example.com\",\"status\":\"mystery\"}],"
            + "\"result_info\":{\"cursor\":\"\"}}";
        var probe = ClientRig.Answering(HttpStatusCode.OK, body);
        var list = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await probe.Client.ProbeAsync(probe.Connection, CancellationToken.None);

        Assert.Null(reply.Refusal);
        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => list.Client.ListRegistrationsAsync(list.Connection, null, 50, CancellationToken.None));
    }

    /// <summary>The records are read page by page until the last one, and unsupported types are left out.</summary>
    [Fact]
    public async Task GetRecordsAsync_SeveralPages_AreReadUntilTheLastAndUnsupportedTypesLeftOut()
    {
        var first = "{\"success\":true,\"result\":[{\"id\":\"rec0001\",\"type\":\"A\",\"name\":\"www.example.com\","
            + "\"content\":\"192.0.2.1\",\"ttl\":1,\"proxied\":true},{\"id\":\"rec0002\",\"type\":\"SRV\","
            + "\"name\":\"example.com\",\"content\":\"0 5 5060 sip.example.net\",\"ttl\":1}],"
            + "\"result_info\":{\"page\":1,\"total_pages\":2}}";
        var second = "{\"success\":true,\"result\":[{\"id\":\"rec0003\",\"type\":\"MX\",\"name\":\"example.com\","
            + "\"content\":\"mail.example.net\",\"ttl\":300,\"priority\":10}],"
            + "\"result_info\":{\"page\":2,\"total_pages\":2}}";
        var pages = new Queue<string>([first, second]);
        var rig = new ClientRig(new ScriptedHandler(
            (_, _) => Task.FromResult(ScriptedHandler.Reply(HttpStatusCode.OK, pages.Dequeue()))));
        var zone = new CloudflareZone(ZoneId, rig.Domain);

        var reply = await rig.Client.GetRecordsAsync(rig.Connection, zone, null, CancellationToken.None);

        Assert.Equal(
            new[]
            {
                "/client/v4/zones/zone0001/dns_records?page=1&per_page=100",
                "/client/v4/zones/zone0001/dns_records?page=2&per_page=100",
            },
            rig.Handler.Requests.Select(request => request.PathAndQuery));
        Assert.Equal(
            new[]
            {
                new RegistrarDnsRecord("rec0001", RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null)
                {
                    Proxied = true,
                },
                new RegistrarDnsRecord("rec0003", RegistrarDnsRecordType.Mx, "@", "mail.example.net", 300, 10),
            },
            reply.Value);
    }

    /// <summary>A read narrowed to a type and a name asks Cloudflare for exactly those records.</summary>
    [Fact]
    public async Task GetRecordsAsync_Narrowed_FiltersByTypeAndCompleteName()
    {
        var empty = "{\"success\":true,\"result\":[],\"result_info\":{\"page\":1,\"total_pages\":0}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, empty);
        var zone = new CloudflareZone(ZoneId, rig.Domain);
        var like = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "_dmarc", "x", 0, null);

        var reply = await rig.Client.GetRecordsAsync(rig.Connection, zone, like, CancellationToken.None);

        Assert.Empty(reply.Value);
        Assert.Equal(
            "/client/v4/zones/zone0001/dns_records?type=TXT&name=_dmarc.example.com&page=1&per_page=100",
            rig.OnlyRequest().PathAndQuery);
    }

    /// <summary>A zone with more pages than the plugin reads is not read, and an exception tells the host.</summary>
    [Fact]
    public async Task GetRecordsAsync_MorePagesThanTheLimit_Throws()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "{\"success\":true,\"result\":[],\"result_info\":{\"page\":1,\"total_pages\":100000}}");
        var zone = new CloudflareZone(ZoneId, rig.Domain);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRecordsAsync(rig.Connection, zone, null, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.TooLarge, thrown.Kind);
        Assert.Equal(CloudflareLimits.MaxRecordPages, rig.Handler.Requests.Count);
    }

    /// <summary>A page without the number of pages, or with an empty element, is not trusted.</summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("{\"success\":true,\"result\":[]}")]
    [InlineData("{\"result_info\":{\"total_pages\":1}}")]
    [InlineData("{\"success\":true,\"result\":[null],\"result_info\":{\"total_pages\":1}}")]
    public async Task GetRecordsAsync_PageNotTrusted_Throws(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);
        var zone = new CloudflareZone(ZoneId, rig.Domain);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetRecordsAsync(rig.Connection, zone, null, CancellationToken.None));
    }

    /// <summary>A transfer check of a name whose extension has no authorization code sends no code.</summary>
    [Fact]
    public async Task CheckTransferAsync_WithoutACode_PostsOnlyTheName()
    {
        var body = "{\"success\":true,\"result\":{\"domains\":{\"example.com\":{\"name\":\"example.com\","
            + "\"transferable\":true,\"reasons\":[]}}}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.CheckTransferAsync(rig.Connection, rig.Domain, null, CancellationToken.None);

        Assert.Equal("{\"domains\":[{\"domain_name\":\"example.com\"}]}", rig.OnlyRequest().Body);
        Assert.True(reply.Value.IsTransferable);
    }

    /// <summary>A page of the list is asked for by its cursor, and the cursor of the next page is read.</summary>
    [Fact]
    public async Task ListRegistrationsAsync_WithACursor_AsksForThePageAndReadsTheNextCursor()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "{\"success\":true,\"result\":[{\"domain_name\":\"example.com\",\"status\":\"active\","
            + "\"expires_at\":\"2027-03-04T05:06:07Z\",\"auto_renew\":true,\"privacy_mode\":\"redaction\","
            + "\"locked\":false}],\"result_info\":{\"count\":1,\"cursor\":\"next 2\",\"per_page\":50}}");

        var reply = await rig.Client.ListRegistrationsAsync(rig.Connection, "a b&c", 50, CancellationToken.None);

        Assert.Equal(
            "/client/v4/" + Registrations + "?per_page=50&cursor=a%20b%26c",
            rig.OnlyRequest().PathAndQuery);
        Assert.Equal("example.com", Assert.Single(reply.Value.Registrations).Name.Name);
        Assert.Equal("next 2", reply.Value.NextCursor);
    }

    /// <summary>
    /// The search is asked for the escaped term and the limit, and the names that can be registered are read.
    /// </summary>
    [Fact]
    public async Task SearchAsync_Term_IsEscapedAndTheRegistrableNamesAreRead()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "{\"success\":true,\"result\":{\"domains\":[{\"name\":\"my-shop.com\",\"registrable\":true,"
            + "\"tier\":\"standard\",\"pricing\":{\"currency\":\"USD\",\"registration_cost\":\"8.57\","
            + "\"renewal_cost\":\"8.57\"}},{\"name\":\"my-shop.net\",\"registrable\":false}]}}");

        var reply = await rig.Client.SearchAsync(rig.Connection, "my shop", 5, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar/domain-search?q=my%20shop&limit=5",
            request.PathAndQuery);
        Assert.Equal("my-shop.com", Assert.Single(reply.Value).Name);
    }

    /// <summary>The DNSSEC of a zone is read from the zone and understood.</summary>
    [Fact]
    public async Task GetDnssecAsync_Zone_IsReadFromItsAddressAndUnderstood()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.OK,
            "{\"success\":true,\"result\":{\"status\":\"active\",\"key_tag\":42,\"algorithm\":\"13\","
            + "\"digest_type\":\"2\",\"digest\":\"ABCDEF\",\"ds\":\"example.com. 3600 IN DS 42 13 2 ABCDEF\"}}");
        var zone = new CloudflareZone(ZoneId, rig.Domain);

        var reply = await rig.Client.GetDnssecAsync(rig.Connection, zone, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/client/v4/zones/zone0001/dnssec", request.PathAndQuery);
        Assert.Equal(CloudflareDnssecStatus.Active, reply.Value.Status);
        Assert.Equal(new RegistrarDsRecord(42, 13, 2, "ABCDEF"), Assert.Single(reply.Value.Records));
    }
}
