using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The settings of a registration: the automatic renewal can be changed, the lock and the privacy can only be answered
/// when they already are as wanted, and every one reads the registration first.
/// </summary>
public sealed class CloudflareSettingsTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The path of the registration, below the path of the API.</summary>
    private const string RegistrationPath =
        "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations/example.com";

    /// <summary>Builds the context of a switch.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    private static RegistrarFlagContext Flag(bool enabled, string name = Name)
    {
        return new RegistrarFlagContext(CloudflareHarness.Connection(), CloudflareHarness.DomainOf(name), enabled);
    }

    /// <summary>The automatic renewal is read, patched once and then holds the wanted state.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_Change_IsReadAndPatchedOnce()
    {
        var harness = new CloudflareHarness();
        var registration = harness.Hold(Name);

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(registration.AutoRenew);
        Assert.Equal(
            new[]
            {
                "GET " + RegistrationPath,
                "GET " + RegistrationPath + "/update-status",
                "PATCH " + RegistrationPath,
            },
            harness.Server.Requests.Select(request => request.Method + " " + request.RoutePath));
        Assert.Equal("{\"auto_renew\":true}", Assert.Single(harness.Server.Changes).Body);
    }

    /// <summary>A repeat finds the state as wanted, is answered as applied and sends nothing.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_StateAlreadyAsWanted_IsAlreadyAppliedAndSendsNoChange()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.AutoRenew = true);

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The renewal can be switched off as well.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_SwitchOff_IsPatched()
    {
        var harness = new CloudflareHarness();
        var registration = harness.Hold(Name, held => held.AutoRenew = true);

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(registration.AutoRenew);
        Assert.Equal("{\"auto_renew\":false}", Assert.Single(harness.Server.Changes).Body);
    }

    /// <summary>
    /// An update that is still running or that failed throws: the host retries, and the retry reads the state again.
    /// </summary>
    /// <param name="state">The state word of the update workflow.</param>
    [Theory]
    [InlineData("in_progress")]
    [InlineData("blocked")]
    [InlineData("failed")]
    public async Task SetAutoRenewAsync_UpdateNotSucceeded_Throws(string state)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.UpdateState = state;

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains(CloudflareOperations.SetAutoRenew, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>An update whose answer is lost has been made; the repeat finds it and patches nothing again.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_AnswerLost_TheRepeatFindsTheStateAsWanted()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.LoseAnswerWhen = request => request.Method == HttpMethod.Patch;

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None));
        harness.Server.LoseAnswerWhen = null;
        var repeat = await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A domain the account does not hold is not found, and nothing is changed.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_UnknownDomain_IsNotFound()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(true, "unknown.com"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A rejected token is refused as access denied.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_RejectedToken_IsRefusedAsAccessDenied()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        var context = Flag(true) with { Connection = CloudflareHarness.Connection() with { ApiKey = "wrong" } };

        var result = await harness.Plugin.SetAutoRenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The lock is answered as applied when it is as wanted, and as not supported when it is not.</summary>
    [Fact]
    public async Task SetRegistrarLockAsync_AsWantedOrNot_IsAppliedOrNotSupported()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var same = await harness.Plugin.SetRegistrarLockAsync(Flag(true), CancellationToken.None);
        var different = await harness.Plugin.SetRegistrarLockAsync(Flag(false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, same.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, different.Outcome);
        Assert.Empty(harness.Server.Changes);
        Assert.True(harness.Server.RegistrationOf(Name).Locked);
    }

    /// <summary>The privacy is answered as applied when it is as wanted, and as not supported when it is not.</summary>
    [Fact]
    public async Task SetWhoisPrivacyAsync_AsWantedOrNot_IsAppliedOrNotSupported()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var same = await harness.Plugin.SetWhoisPrivacyAsync(Flag(true), CancellationToken.None);
        var different = await harness.Plugin.SetWhoisPrivacyAsync(Flag(false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, same.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, different.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A domain without privacy is answered as applied for the wish to have none.</summary>
    [Fact]
    public async Task SetWhoisPrivacyAsync_PrivacyOffAndWantedOff_IsAlreadyApplied()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Privacy = false);

        var result = await harness.Plugin.SetWhoisPrivacyAsync(Flag(false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// Preparing an outgoing transfer is applied for a domain that is not locked, and not supported for a locked one,
    /// because the API cannot unlock a domain.
    /// </summary>
    [Fact]
    public async Task InitiateOutgoingTransferAsync_UnlockedOrLocked_IsAppliedOrNotSupported()
    {
        var harness = new CloudflareHarness();
        harness.Hold("open.com", registration => registration.Locked = false);
        harness.Hold("shut.com");

        var open = await harness.Plugin.InitiateOutgoingTransferAsync(
            CloudflareHarness.ContextOf("open.com"),
            CancellationToken.None);
        var shut = await harness.Plugin.InitiateOutgoingTransferAsync(
            CloudflareHarness.ContextOf("shut.com"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, open.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, shut.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The state of a registration is reported for the check on an order: active ends the polling.</summary>
    [Fact]
    public async Task CheckDomainActiveAsync_ActiveRegistration_EndsThePolling()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var context = CloudflareHarness.ContextOf(Name);

        var result = await harness.Plugin.CheckDomainActiveAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), result.Value?.ExpiresAt);
    }

    /// <summary>A registration or a transfer that is still pending keeps the host polling.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("registration_pending")]
    [InlineData("transfer_pending")]
    public async Task CheckDomainActiveAsync_PendingRegistration_KeepsThePollingGoing(string status)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration =>
        {
            registration.Status = status;
            registration.ExpiresAt = null;
        });

        var context = CloudflareHarness.ContextOf(Name);

        var result = await harness.Plugin.CheckDomainActiveAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Null(result.Value?.ExpiresAt);
    }

    /// <summary>A registration that is expired or on its way out will not turn active, so it is refused.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("expired")]
    [InlineData("suspended")]
    [InlineData("redemption_period")]
    [InlineData("pending_delete")]
    public async Task CheckDomainActiveAsync_RegistrationThatCannotBecomeActive_IsRefused(string status)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Status = status);

        var context = CloudflareHarness.ContextOf(Name);

        var result = await harness.Plugin.CheckDomainActiveAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
    }

    /// <summary>A domain the account does not hold is not found.</summary>
    [Fact]
    public async Task CheckDomainActiveAsync_UnknownDomain_IsNotFound()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.CheckDomainActiveAsync(
            CloudflareHarness.ContextOf("unknown.com"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A status word that is not on the documented list is not guessed at: the plugin throws.</summary>
    [Fact]
    public async Task CheckDomainActiveAsync_UndocumentedStatus_Throws()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name, registration => registration.Status = "mystery");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.CheckDomainActiveAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None));
    }

    /// <summary>The patch asks Cloudflare to answer at once; the reads do not.</summary>
    [Fact]
    public async Task SetAutoRenewAsync_Change_AsksForAnAsynchronousAnswerOnThePatchOnly()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal("respond-async", Assert.Single(harness.Server.Changes).Prefer);
        Assert.Single(harness.Server.Requests, request => request.Prefer.Length > 0);
    }

    /// <summary>
    /// An update whose answer was lost may still be running: the repeat finds its workflow, patches nothing and throws
    /// so the host retries once it has finished.
    /// </summary>
    /// <param name="state">The state word of the earlier update.</param>
    [Theory]
    [InlineData("pending")]
    [InlineData("in_progress")]
    [InlineData("blocked")]
    public async Task SetAutoRenewAsync_EarlierUpdateStillGoing_ThrowsAndPatchesNothing(string state)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.StartWorkflow("update-status", Name, state);

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>An earlier update that is over does not stop a new one.</summary>
    /// <param name="state">The state word of the earlier update.</param>
    [Theory]
    [InlineData("succeeded")]
    [InlineData("failed")]
    public async Task SetAutoRenewAsync_EarlierUpdateOver_PatchesAgain(string state)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.StartWorkflow("update-status", Name, state);

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }
}
