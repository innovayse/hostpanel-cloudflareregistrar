using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The operations that change or read the settings of a registration the account holds. Cloudflare changes the
/// automatic renewal only; the lock and the privacy can be read but not changed. Each operation reads the registration
/// first, so a state that is already as wanted is answered as already applied and nothing is sent.
/// </summary>
internal sealed class CloudflareSettingsOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly CloudflareDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="CloudflareSettingsOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    public CloudflareSettingsOperations(ICloudflareApi api, CloudflareDomainLoader loader)
    {
        _api = api;
        _loader = loader;
    }

    /// <summary>Answers a request to unlock a domain so that it can leave: applied when it is unlocked.</summary>
    /// <remarks>
    /// The API cannot change the lock of a registration: its update call accepts the automatic renewal only.
    /// </remarks>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a domain that is not locked, <c>NotFound</c>, a refusal of the read, or
    /// <c>NotSupported</c> for a domain that is locked.
    /// </returns>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return AnswerFlagAsync(context.Connection, context.Domain, info => !info.Locked, ct);
    }

    /// <summary>Switches the automatic renewal of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c>, <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c> or a refusal.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, an earlier update is still running, or the update has not finished or
    /// failed; the host retries and the retry reads the state again.
    /// </exception>
    public async Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadRegistrationAsync(context.Connection, context.Domain, ct);
        if (loaded.Refusal is { } loadRefusal)
        {
            return CloudflareOutcomes.ActionFailure(loadRefusal);
        }

        if (loaded.Value.AutoRenew == context.Enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var earlier = await _api.GetWorkflowAsync(loaded.Connection, loaded.Name, CloudflareWorkflowKind.Update, ct);
        if (earlier.Refusal is { } earlierRefusal && earlierRefusal != CloudflareRefusal.NotFound)
        {
            return CloudflareOutcomes.ActionFailure(earlierRefusal);
        }

        if (earlier.Refusal is null && earlier.Value.IsUnderWay)
        {
            // An update whose answer was lost or timed out is still running: a second one would race it.
            throw CloudflareUnavailableException.Unexpected(
                CloudflareOperations.SetAutoRenew,
                "an earlier update has not finished");
        }

        var reply = await _api.SetAutoRenewAsync(loaded.Connection, loaded.Name, context.Enabled, ct);
        if (reply.Refusal is { } refusal)
        {
            return CloudflareOutcomes.ActionFailure(refusal);
        }

        if (reply.Value.State != CloudflareWorkflowState.Succeeded)
        {
            throw CloudflareUnavailableException.Unexpected(
                CloudflareOperations.SetAutoRenew,
                "the update has not succeeded");
        }

        return OperationResult<RegistrarRefusalReason>.Done();
    }

    /// <summary>Answers a switch of the registrar lock: applied when the state matches, else not supported.</summary>
    /// <remarks>
    /// The API cannot change the lock of a registration: its update call accepts the automatic renewal only.
    /// </remarks>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c>, a refusal of the read, or
    /// <c>NotSupported</c> for a change.
    /// </returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return AnswerFlagAsync(context.Connection, context.Domain, info => info.Locked == context.Enabled, ct);
    }

    /// <summary>Answers a switch of WHOIS privacy: applied when the state matches, otherwise not supported.</summary>
    /// <remarks>
    /// The API cannot change the privacy of a registration: its update call accepts the automatic renewal only. The
    /// privacy is chosen with the registration or the transfer.
    /// </remarks>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a domain already in the state, <c>NotFound</c>, a refusal of the read, or
    /// <c>NotSupported</c> for a change.
    /// </returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return AnswerFlagAsync(context.Connection, context.Domain, info => info.Privacy == context.Enabled, ct);
    }

    /// <summary>
    /// Answers a switch that the API cannot make: applied when the registration is in the wanted state, otherwise not
    /// supported.
    /// </summary>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="isAsWanted">Tells whether the registration is already in the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> when the state matches, <c>NotFound</c> or a refusal of the read, otherwise
    /// <c>NotSupported</c>.
    /// </returns>
    private async Task<OperationResult<RegistrarRefusalReason>> AnswerFlagAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<CloudflareDomainInfo, bool> isAsWanted,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadRegistrationAsync(connection, domain, ct);
        if (loaded.Refusal is { } refusal)
        {
            return CloudflareOutcomes.ActionFailure(refusal);
        }

        return isAsWanted(loaded.Value)
            ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
            : OperationResult<RegistrarRefusalReason>.NotSupported();
    }
}
