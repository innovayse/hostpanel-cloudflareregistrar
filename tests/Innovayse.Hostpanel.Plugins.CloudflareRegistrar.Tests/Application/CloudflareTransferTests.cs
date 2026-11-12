using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// Transferring a domain in: the state is read first, a read only check gives the documented refusals, and only then is
/// the transfer started.
/// </summary>
public sealed class CloudflareTransferTests
{
    /// <summary>The domain the tests move.</summary>
    private const string Name = "example.com";

    /// <summary>The authorization code the tests send. Made up.</summary>
    private const string Code = "AUTH-CODE-1234";

    /// <summary>The path of the incoming transfer of the domain, below the path of the API.</summary>
    private const string TransferPath =
        "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations/example.com/transfer-in";

    /// <summary>Builds a transfer.</summary>
    /// <param name="code">The authorization code.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext Transfer(string code = Code, bool testMode = false)
    {
        return new RegistrarTransferContext(
            CloudflareHarness.Connection(testMode),
            Name,
            code,
            true,
            FakeContacts.Host());
    }

    /// <summary>A transfer is read, checked and started once, and it keeps the host polling.</summary>
    [Fact]
    public async Task TransferAsync_NewDomain_IsReadCheckedAndStartedOnce()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Null(result.Value?.ExpiresAt);
        Assert.Equal(
            new[]
            {
                "GET accounts/" + CloudflareHarness.AccountId + "/registrar/registrations/example.com",
                "GET " + TransferPath + "-status",
                "POST accounts/" + CloudflareHarness.AccountId + "/registrar/domain-transfer-check",
                "POST " + TransferPath,
            },
            harness.Server.Requests.Select(request => request.Method + " " + request.RoutePath));
        var start = Assert.Single(harness.Server.Changes);
        Assert.Contains("\"auth_code\":\"QVVUSC1DT0RFLTEyMzQ=\"", start.Body, StringComparison.Ordinal);
        Assert.Contains("\"privacy_mode\":\"redaction\"", start.Body, StringComparison.Ordinal);
        Assert.Equal("transfer_pending", harness.Server.RegistrationOf(Name).Status);
    }

    /// <summary>The code is sent trimmed to the check and the transfer, in base64, and never in an address.</summary>
    [Fact]
    public async Task TransferAsync_CodeWithWhiteSpace_IsTrimmedAndEncoded()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.TransferAsync(Transfer("  " + Code + " "), CancellationToken.None);

        Assert.All(
            harness.Server.Requests.Where(request => request.Method == HttpMethod.Post),
            request => Assert.Contains("QVVUSC1DT0RFLTEyMzQ=", request.Body, StringComparison.Ordinal));
        Assert.All(
            harness.Server.Requests,
            request => Assert.DoesNotContain(Code, request.PathAndQuery, StringComparison.Ordinal));
    }

    /// <summary>A domain the account holds, under way or complete, is the earlier attempt: nothing starts.</summary>
    /// <param name="status">The status word of the held registration.</param>
    /// <param name="polls">Whether the host must keep polling.</param>
    [Theory]
    [InlineData("transfer_pending", true)]
    [InlineData("active", false)]
    public async Task TransferAsync_DomainTheAccountHolds_IsAlreadyAppliedAndNothingIsStarted(string status, bool polls)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Status = status);

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.Equal(polls, result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
        Assert.Single(harness.Server.Requests);
    }

    /// <summary>A held domain that is expired or on its way out is refused, not reported as done.</summary>
    [Fact]
    public async Task TransferAsync_HeldDomainThatIsNotActive_IsRefused()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Status = "expired");

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The documented reasons of the transfer check decide the refusal, and nothing is started.</summary>
    /// <param name="reasons">The reason words of the check, separated by commas.</param>
    /// <param name="expected">The refusal reason.</param>
    [Theory]
    [InlineData("invalid_auth_code", RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData("invalid_auth_code_format", RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData("extension_not_supported_via_api", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("extension_not_supported", RegistrarRefusalReason.TldNotSupported)]
    [InlineData("domain_locked", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_premium", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("extension_disallows_transfer", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_not_exists", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_on_cloudflare", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("registry_status", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_outside_transfer_window", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_max_term", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("dnssec_enabled", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("zone_not_found", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("zone_status_invalid", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("invalid_zone_plan", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_unsupported", RegistrarRefusalReason.TransferNotAllowed)]
    [InlineData("domain_locked,invalid_auth_code", RegistrarRefusalReason.EppCodeInvalid)]
    [InlineData("domain_locked,extension_not_supported", RegistrarRefusalReason.TldNotSupported)]
    public async Task TransferAsync_BlockedByTheCheck_IsRefusedForTheDocumentedReason(
        string reasons,
        RegistrarRefusalReason expected)
    {
        var harness = new CloudflareHarness();
        harness.Server.TransferBlocks[Name] = reasons.Split(',');

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(expected, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>Input that cannot be transferred is refused before anything is sent.</summary>
    [Fact]
    public async Task TransferAsync_InputThatCannotBeTransferred_IsRefusedWithoutSendingAnything()
    {
        var harness = new CloudflareHarness();
        var connection = CloudflareHarness.Connection();

        var badName = await harness.Plugin.TransferAsync(
            new RegistrarTransferContext(connection, "a b", Code, false, FakeContacts.Host()),
            CancellationToken.None);
        var noCode = await harness.Plugin.TransferAsync(Transfer("  "), CancellationToken.None);
        var noCity = await harness.Plugin.TransferAsync(
            new RegistrarTransferContext(connection, Name, Code, false, FakeContacts.Host() with { City = " " }),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, badName.Reason);
        Assert.Equal(RegistrarRefusalReason.EppCodeInvalid, noCode.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, noCity.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The sandbox has no transfers in, so in test mode the operation is not supported.</summary>
    [Fact]
    public async Task TransferAsync_TestMode_IsNotSupportedAndSendsNothing()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TransferAsync(Transfer(testMode: true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account that is not configured is refused as access denied, and nothing is sent.</summary>
    [Fact]
    public async Task TransferAsync_UnconfiguredAccount_IsRefusedAsAccessDenied()
    {
        var harness = new CloudflareHarness();
        var context = Transfer() with { Connection = CloudflareHarness.Connection() with { AccountName = null } };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A transfer whose workflow failed throws, because the reason of a failure is not documented.</summary>
    [Fact]
    public async Task TransferAsync_WorkflowFailed_Throws()
    {
        var harness = new CloudflareHarness();
        harness.Server.TransferState = "failed";

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.TransferAsync(Transfer(), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains(CloudflareOperations.TransferIn, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A transfer whose answer is lost has started; the repeat finds it and starts nothing again.</summary>
    [Fact]
    public async Task TransferAsync_AnswerLost_TheRepeatFindsTheTransfer()
    {
        var harness = new CloudflareHarness();
        harness.Server.LoseAnswerWhen = request => request.RoutePath == TransferPath;

        var lost = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.TransferAsync(Transfer(), CancellationToken.None));
        harness.Server.LoseAnswerWhen = null;
        var repeat = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(CloudflareFailureKind.ServerError, lost.Kind);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.True(repeat.Value?.RequiresPolling);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>The start of the transfer asks Cloudflare to answer at once; the reads and the check do not.</summary>
    [Fact]
    public async Task TransferAsync_NewDomain_AsksForAnAsynchronousAnswerOnTheStartOnly()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal("respond-async", Assert.Single(harness.Server.Changes).Prefer);
        Assert.Single(harness.Server.Requests, request => request.Prefer.Length > 0);
    }

    /// <summary>
    /// A transfer whose answer was lost may be under way although the registration does not show: the repeat finds the
    /// workflow, starts nothing and keeps the host polling.
    /// </summary>
    /// <param name="state">The state word of the earlier workflow.</param>
    [Theory]
    [InlineData("pending")]
    [InlineData("in_progress")]
    [InlineData("action_required")]
    [InlineData("blocked")]
    public async Task TransferAsync_EarlierTransferStillGoing_IsAlreadyAppliedAndStartsNothing(string state)
    {
        var harness = new CloudflareHarness();
        harness.Server.StartWorkflow("transfer-in-status", Name, state);

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>An earlier transfer workflow that failed does not stop a new one.</summary>
    [Fact]
    public async Task TransferAsync_EarlierTransferFailed_StartsAgain()
    {
        var harness = new CloudflareHarness();
        harness.Server.StartWorkflow("transfer-in-status", Name, "failed");

        var result = await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>
    /// A name below uk has no authorization code at its registry, so the transfer needs none and sends none, whether
    /// the host holds a code or not.
    /// </summary>
    /// <param name="code">The code the host holds; empty for none.</param>
    [Theory]
    [InlineData("")]
    [InlineData(Code)]
    public async Task TransferAsync_UkName_NeedsNoCodeAndSendsNone(string code)
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarTransferContext(
            CloudflareHarness.Connection(),
            "example.co.uk",
            code,
            true,
            FakeContacts.Host());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.All(
            harness.Server.Requests.Where(request => request.Method == HttpMethod.Post),
            request => Assert.DoesNotContain("auth_code", request.Body, StringComparison.Ordinal));
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>Every other name still needs the code: without one it is refused before anything is sent.</summary>
    [Fact]
    public async Task TransferAsync_NameWithoutUkAndWithoutACode_IsRefused()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarTransferContext(
            CloudflareHarness.Connection(),
            "example.uk.com",
            string.Empty,
            true,
            FakeContacts.Host());

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.EppCodeInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}
