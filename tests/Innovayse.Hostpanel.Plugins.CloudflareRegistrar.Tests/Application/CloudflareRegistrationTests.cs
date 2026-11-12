using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// Registering a domain: the state is read first, the name is checked before it is bought, and every refusal comes from
/// a reason Cloudflare documents.
/// </summary>
public sealed class CloudflareRegistrationTests
{
    /// <summary>The domain the tests register.</summary>
    private const string Name = "example.com";

    /// <summary>The path of the registrations of the account, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>Builds a registration.</summary>
    /// <param name="years">The period.</param>
    /// <param name="privacy">Whether privacy is bought.</param>
    /// <param name="nameservers">The name servers the host wants.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Register(
        int years = 1,
        bool privacy = false,
        IReadOnlyList<string>? nameservers = null,
        string name = Name)
    {
        return new RegistrarRegisterContext(
            CloudflareHarness.Connection(),
            name,
            years,
            privacy,
            true,
            nameservers ?? [],
            FakeContacts.Host());
    }

    /// <summary>A domain the account already holds is the earlier attempt: nothing is bought or read further.</summary>
    [Fact]
    public async Task RegisterAsync_DomainTheAccountHolds_IsAlreadyAppliedAndNothingIsBought()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), result.Value?.ExpiresAt);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
        Assert.Single(harness.Server.Requests);
    }

    /// <summary>A held domain that is still being registered keeps the host polling.</summary>
    [Fact]
    public async Task RegisterAsync_HeldDomainStillPending_IsAlreadyAppliedAndKeepsPolling()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration =>
        {
            registration.Status = "registration_pending";
            registration.ExpiresAt = null;
        });

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A held domain that is expired or on its way out is refused, not reported as done.</summary>
    /// <param name="status">The status word of the held registration.</param>
    [Theory]
    [InlineData("expired")]
    [InlineData("suspended")]
    [InlineData("redemption_period")]
    [InlineData("pending_delete")]
    public async Task RegisterAsync_HeldDomainThatIsNotActive_IsRefusedAndNothingIsBought(string status)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Status = status);

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// A new domain is read, its workflow is looked for, its name and extension are checked and then it is registered,
    /// once, with the options the host chose; a finished registration is answered with its expiry and no polling.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_NewDomain_IsReadCheckedAndRegisteredOnce()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.RegisterAsync(Register(2, true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.Equal(new DateTimeOffset(2027, 11, 12, 0, 0, 0, TimeSpan.Zero), result.Value?.ExpiresAt);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Equal(
            new[]
            {
                "GET " + Registrations + "/example.com",
                "GET " + Registrations + "/example.com/registration-status",
                "POST accounts/" + CloudflareHarness.AccountId + "/registrar/domain-check",
                "GET accounts/" + CloudflareHarness.AccountId + "/registrar/extensions/com",
                "POST " + Registrations,
            },
            harness.Server.Requests.Select(request => request.Method + " " + request.RoutePath));
        var purchase = Assert.Single(harness.Server.Changes);
        Assert.Contains("\"years\":2", purchase.Body, StringComparison.Ordinal);
        Assert.Contains("\"privacy_mode\":\"redaction\"", purchase.Body, StringComparison.Ordinal);
        Assert.Contains("\"auto_renew\":true", purchase.Body, StringComparison.Ordinal);
        Assert.True(harness.Server.RegistrationOf(Name).Privacy);
    }

    /// <summary>
    /// The name servers of the host are not sent: every domain at Cloudflare Registrar uses Cloudflare's own, and the
    /// API has no member for them. The registration still goes through.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_WithNameservers_RegistersWithoutSendingThem()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.RegisterAsync(
            Register(nameservers: ["ns1.example.net", "ns2.example.net"]),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var purchase = Assert.Single(harness.Server.Changes);
        Assert.DoesNotContain("ns1.example.net", purchase.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("nameserver", purchase.Body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A registration still running is accepted and keeps the host polling, without an expiry.</summary>
    [Fact]
    public async Task RegisterAsync_WorkflowStillRunning_KeepsThePollingGoing()
    {
        var harness = new CloudflareHarness();
        harness.Server.RegistrationState = "in_progress";

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Null(result.Value?.ExpiresAt);
        Assert.Equal("registration_pending", harness.Server.RegistrationOf(Name).Status);
    }

    /// <summary>A registration that waits for the owner or for the registry is accepted too.</summary>
    /// <param name="state">The state word of the workflow.</param>
    [Theory]
    [InlineData("pending")]
    [InlineData("action_required")]
    [InlineData("blocked")]
    public async Task RegisterAsync_WorkflowWaiting_KeepsThePollingGoing(string state)
    {
        var harness = new CloudflareHarness();
        harness.Server.RegistrationState = state;

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
    }

    /// <summary>
    /// A registration whose workflow failed throws: the reason of a failure is not documented, so it is not turned into
    /// a refusal, and the host retries after it has read the state again.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_WorkflowFailed_Throws()
    {
        var harness = new CloudflareHarness();
        harness.Server.RegistrationState = "failed";

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains(CloudflareOperations.Register, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A name the check says is taken or premium is refused as unavailable, and nothing is bought.</summary>
    /// <param name="reason">The reason word of the check.</param>
    [Theory]
    [InlineData("domain_unavailable")]
    [InlineData("domain_premium")]
    public async Task RegisterAsync_NameThatCannotBeRegistered_IsRefusedAsUnavailable(string reason)
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames[Name] = reason;

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A premium name that the check calls registrable is not registered through the API either.</summary>
    [Fact]
    public async Task RegisterAsync_RegistrableAtAPremiumTier_IsRefusedAsUnavailable()
    {
        var harness = new CloudflareHarness();
        harness.Server.PremiumNames.Add(Name);

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>An extension the API does not sell is refused as a top level domain that is not supported.</summary>
    /// <param name="reason">The reason word of the check.</param>
    [Theory]
    [InlineData("extension_not_supported_via_api")]
    [InlineData("extension_not_supported")]
    [InlineData("extension_disallows_registration")]
    public async Task RegisterAsync_ExtensionNotSold_IsRefusedAsTldNotSupported(string reason)
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames["name.uk"] = reason;

        var result = await harness.Plugin.RegisterAsync(Register(name: "name.uk"), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// Input that cannot be registered is refused before anything is sent: a name that cannot be a domain, a period
    /// outside 1 to 10 years, and a contact that is incomplete or whose phone number is not of the documented form.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_InputThatCannotBeRegistered_IsRefusedWithoutSendingAnything()
    {
        var harness = new CloudflareHarness();
        var contact = FakeContacts.Host();
        var connection = CloudflareHarness.Connection();

        var badName = await harness.Plugin.RegisterAsync(Register(name: "a b"), CancellationToken.None);
        var tooShort = await harness.Plugin.RegisterAsync(Register(0), CancellationToken.None);
        var tooLong = await harness.Plugin.RegisterAsync(Register(11), CancellationToken.None);
        var noStreet = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, Name, 1, false, false, [], contact with { Address1 = " " }),
            CancellationToken.None);
        var oddPhone = await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, Name, 1, false, false, [], contact with { Phone = "+15550100" }),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, badName.Reason);
        Assert.Equal(RegistrarRefusalReason.Other, tooShort.Reason);
        Assert.Equal(RegistrarRefusalReason.Other, tooLong.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, noStreet.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, oddPhone.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account that is not configured, or whose token Cloudflare rejects, is refused for access.</summary>
    [Fact]
    public async Task RegisterAsync_UnconfiguredOrRejectedAccount_IsRefusedAsAccessDenied()
    {
        var harness = new CloudflareHarness();
        var unconfigured = new RegistrarRegisterContext(
            CloudflareHarness.Connection() with { ApiKey = null },
            Name,
            1,
            false,
            false,
            [],
            FakeContacts.Host());
        var rejected = unconfigured with { Connection = CloudflareHarness.Connection() with { ApiKey = "wrong" } };

        var first = await harness.Plugin.RegisterAsync(unconfigured, CancellationToken.None);
        var requestsAfterFirst = harness.Server.Requests.Count;
        var second = await harness.Plugin.RegisterAsync(rejected, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, first.Reason);
        Assert.Equal(0, requestsAfterFirst);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, second.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// A registration whose answer is lost has been made; the repeat finds it held and is answered as applied with the
    /// same reference, so the domain is bought once.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_AnswerLost_TheRepeatFindsTheDomainAndBuysNothingAgain()
    {
        var harness = new CloudflareHarness();
        harness.Server.LoseAnswerWhen = request =>
            request.Method == HttpMethod.Post && request.RoutePath == Registrations;

        var lost = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(), CancellationToken.None));
        harness.Server.LoseAnswerWhen = null;
        var repeat = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(CloudflareFailureKind.ServerError, lost.Kind);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(Name, repeat.Value?.RegistrarRef);
        Assert.Single(harness.Server.Changes, request => request.RoutePath == Registrations);
    }

    /// <summary>
    /// A refusal the documentation does not describe is not reported as a refusal: whether money was spent is not
    /// known, so the plugin throws and the host retries.
    /// </summary>
    /// <param name="status">The HTTP status of the answer to the purchase.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task RegisterAsync_UndocumentedRefusalOfThePurchase_Throws(HttpStatusCode status)
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post && request.RoutePath == Registrations
            ? ScriptedHandler.Reply(status, "{\"errors\":[{\"code\":1,\"message\":\"no funds\"}]}")
            : null;

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.False(harness.Server.Holds(Name));
    }

    /// <summary>A rate limit or a server error while the state is read throws before anything is bought.</summary>
    [Fact]
    public async Task RegisterAsync_RateLimitedRead_ThrowsBeforeBuyingAnything()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(HttpStatusCode.TooManyRequests, string.Empty);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.RateLimited, thrown.Kind);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// The purchase asks Cloudflare to answer at once and let the workflow run, so the connection is not held past the
    /// deadline; the reads do not.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_NewDomain_AsksForAnAsynchronousAnswerOnThePurchaseOnly()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal("respond-async", Assert.Single(harness.Server.Changes).Prefer);
        Assert.All(
            harness.Server.Requests.Where(request => request.Method == HttpMethod.Get),
            request => Assert.Equal(string.Empty, request.Prefer));
    }

    /// <summary>
    /// An earlier attempt whose answer was lost may still be running although the registration does not show: the
    /// repeat finds the workflow, buys nothing and keeps the host polling.
    /// </summary>
    /// <param name="state">The state word of the earlier workflow.</param>
    [Theory]
    [InlineData("pending")]
    [InlineData("in_progress")]
    [InlineData("action_required")]
    [InlineData("blocked")]
    public async Task RegisterAsync_EarlierWorkflowStillGoing_IsAlreadyAppliedAndBuysNothing(string state)
    {
        var harness = new CloudflareHarness();
        harness.Server.StartWorkflow("registration-status", Name, state);

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>An earlier workflow that is over does not stop a new registration.</summary>
    /// <param name="state">The state word of the earlier workflow.</param>
    [Theory]
    [InlineData("failed")]
    [InlineData("succeeded")]
    public async Task RegisterAsync_EarlierWorkflowOver_RegistersAgain(string state)
    {
        var harness = new CloudflareHarness();
        harness.Server.StartWorkflow("registration-status", Name, state);

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>
    /// An extension whose registration schema asks for registry specific contact values or for acknowledgements, which
    /// the plugin does not send, is refused up front instead of being sent to fail.
    /// </summary>
    /// <param name="member">The member the schema defines.</param>
    [Theory]
    [InlineData("contact_extensions")]
    [InlineData("acknowledgements")]
    public async Task RegisterAsync_ExtensionAsksForWhatIsNotSent_IsRefusedAsTldNotSupported(string member)
    {
        var harness = new CloudflareHarness();
        harness.Server.ExtensionMembers["com"] = [member];

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A schema that defines only members the plugin sends does not stop the registration.</summary>
    [Fact]
    public async Task RegisterAsync_ExtensionAsksForWhatIsSent_IsRegistered()
    {
        var harness = new CloudflareHarness();
        harness.Server.ExtensionMembers["com"] = ["years", "privacy_mode"];

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>The extension asked about is the whole suffix after the first label of the name.</summary>
    [Fact]
    public async Task RegisterAsync_NameWithASecondLevelExtension_AsksAboutTheWholeSuffix()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.RegisterAsync(Register(name: "example.co.uk"), CancellationToken.None);

        Assert.Contains(
            harness.Server.Requests,
            request => request.RoutePath == "accounts/" + CloudflareHarness.AccountId + "/registrar/extensions/co.uk");
    }

    /// <summary>A registration whose check Cloudflare rejects with a documented code is a refused extension.</summary>
    [Fact]
    public async Task RegisterAsync_CheckRejectedWithADocumentedCode_IsRefusedAsTldNotSupported()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = request => request.RoutePath.EndsWith("domain-check", StringComparison.Ordinal)
            ? ScriptedHandler.Reply(
                HttpStatusCode.BadRequest,
                "{\"success\":false,\"errors\":[{\"code\":1008,\"message\":\"rejected\"}],\"result\":null}")
            : null;

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }
}
