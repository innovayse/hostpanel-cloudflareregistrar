using System.Net;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The token, the authorization code and the personal data of a contact reach Cloudflare and nothing else: not an
/// address, not a log line, not an exception, not a printed record.
/// </summary>
public sealed class CloudflareSecretHandlingTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The authorization code the tests send. Made up.</summary>
    private const string EppCode = "EPP-SECRET-8080";

    /// <summary>The code as it is sent, in base64.</summary>
    private const string EncodedCode = "RVBQLVNFQ1JFVC04MDgw";

    /// <summary>Personal data of the contact the tests send. Made up.</summary>
    private static readonly string[] PersonalData =
    [
        "jane.doe@example.test",
        "1 Example Street",
        "Example City",
        "+1.5550100",
        "Example Trading",
        "Jane Doe",
    ];

    /// <summary>Runs registrations, transfers and changes, successful and refused.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes when every operation was run, whatever it answered.</returns>
    private static async Task RunBusyDayAsync(CloudflareHarness harness)
    {
        var connection = CloudflareHarness.Connection();
        var contact = FakeContacts.Host();
        var ct = CancellationToken.None;
        await Quietly(() => harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, Name, 1, true, false, ["ns1.example.net"], contact),
            ct));
        await Quietly(() => harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, "second.com", 1, false, false, [], contact),
            ct));
        await Quietly(() => harness.Plugin.TransferAsync(
            new RegistrarTransferContext(connection, "moved.com", EppCode, false, contact),
            ct));
        await Quietly(() => harness.Plugin.GetEppCodeAsync(
            new RegistrarDomainContext(connection, CloudflareHarness.DomainOf(Name)),
            ct));
    }

    /// <summary>Runs an operation and lets it fail: what it throws is checked by the tests that ask for it.</summary>
    /// <typeparam name="T">What the operation answers.</typeparam>
    /// <param name="operation">The operation.</param>
    /// <returns>A task that completes when the operation did, whatever came of it.</returns>
    private static async Task Quietly<T>(Func<Task<T>> operation)
    {
        try
        {
            await operation();
        }
        catch (CloudflareUnavailableException)
        {
            // The busy day goes on after a failure: the exception is the subject of other tests.
        }
    }

    /// <summary>No request carries the token or the code outside the header and the body it belongs to.</summary>
    [Fact]
    public async Task Requests_TokenAndCode_AreNotInAnyAddress()
    {
        var harness = new CloudflareHarness();

        await RunBusyDayAsync(harness);

        Assert.NotEmpty(harness.Server.Requests);
        Assert.All(harness.Server.Requests, request =>
        {
            var address = request.PathAndQuery;
            Assert.DoesNotContain(CloudflareHarness.Token, address + request.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(EppCode, address, StringComparison.Ordinal);
            Assert.DoesNotContain(EncodedCode, address, StringComparison.Ordinal);
            Assert.All(PersonalData, item => Assert.DoesNotContain(item, address, StringComparison.Ordinal));
        });
    }

    /// <summary>The plain code is never sent: only its base64 form is, as the documentation asks.</summary>
    [Fact]
    public async Task Requests_Code_IsOnlySentInBase64()
    {
        var harness = new CloudflareHarness();

        await RunBusyDayAsync(harness);

        var bodies = harness.Server.Requests.Select(request => request.Body).ToList();
        Assert.Contains(bodies, body => body.Contains(EncodedCode, StringComparison.Ordinal));
        Assert.All(bodies, body => Assert.DoesNotContain(EppCode, body, StringComparison.Ordinal));
    }

    /// <summary>
    /// No log line, whatever the answers were, carries a token, a code or a detail of a contact, even when the answer
    /// of Cloudflare echoes them.
    /// </summary>
    /// <param name="status">The HTTP status the fake gives to every change, or zero for the fake's own answers.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(422)]
    [InlineData(403)]
    [InlineData(409)]
    public async Task Logs_AfterABusyDay_CarryNoSecretAndNoPersonalData(int status)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        if (status != 0)
        {
            var echo = string.Join(' ', PersonalData) + " " + EppCode + " " + CloudflareHarness.Token;
            harness.Server.Interceptor = request => request.Method == HttpMethod.Get
                ? null
                : ScriptedHandler.Reply(
                    (HttpStatusCode)status,
                    "{\"success\":false,\"errors\":[{\"code\":10000,\"message\":\"" + echo + "\"}]}");
        }

        await RunBusyDayAsync(harness);

        var forbidden = PersonalData
            .Concat([EppCode, EncodedCode, CloudflareHarness.Token, "Jane", "Doe"])
            .ToList();
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.All(
                forbidden,
                secret => Assert.DoesNotContain(secret, entry.Message, StringComparison.Ordinal)));
    }

    /// <summary>The message of an exception names the operation and the status and never the body.</summary>
    [Fact]
    public async Task Exceptions_AfterAServerError_CarryNoBody()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.InternalServerError,
            string.Join(' ', PersonalData) + " " + EppCode);

        var context = new RegistrarTransferContext(
            CloudflareHarness.Connection(),
            "moved.com",
            EppCode,
            false,
            FakeContacts.Host());

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.TransferAsync(context, CancellationToken.None));

        Assert.All(PersonalData, item => Assert.DoesNotContain(item, thrown.Message, StringComparison.Ordinal));
        Assert.DoesNotContain(EppCode, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(EppCode, thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(CloudflareHarness.Token, thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The records the plugin builds print without a secret, a code or a detail of a contact.</summary>
    [Fact]
    public void ToString_RecordsThatHoldSecrets_HideSecretsAndPersonalData()
    {
        var contact = FakeContacts.Host();
        var domain = new CloudflareDomainName(Name);
        var transfer = new CloudflareTransfer(domain, EppCode, false, contact);
        var registration = new CloudflareRegistration(domain, 1, true, false, contact);
        var connection = CloudflareHarness.CheckedConnection();
        var call = new CloudflareCall(
            CloudflareOperations.TransferIn,
            HttpMethod.Post,
            "accounts/x/registrar/registrations/example.com/transfer-in",
            EppCode + contact.Email);
        var reply = new CloudflareHttpReply(HttpStatusCode.OK, contact.Email + EppCode);

        foreach (var printed in new object[] { transfer, registration, connection, call, reply })
        {
            RegistrarContract.AssertHidesSecrets(
                printed,
                [EppCode, CloudflareHarness.Token, CloudflareHarness.AccountId, .. PersonalData, "Jane", "Doe"]);
        }
    }

    /// <summary>The printed form of the results of the plugin hides the secrets the host fed in.</summary>
    [Fact]
    public async Task Results_OfARegistrationAndAnAvailabilityCheck_HideTheSecretsWhenPrinted()
    {
        var harness = new CloudflareHarness();
        var registered = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(
                CloudflareHarness.Connection(),
                Name,
                1,
                false,
                false,
                [],
                FakeContacts.Host()),
            CancellationToken.None);
        var checkedName = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(CloudflareHarness.Connection(), "free.com"),
            CancellationToken.None);

        RegistrarContract.AssertHidesSecrets(registered, CloudflareHarness.Token, CloudflareHarness.AccountId);
        RegistrarContract.AssertHidesSecrets(checkedName, CloudflareHarness.Token, CloudflareHarness.AccountId);
    }
}
