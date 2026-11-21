using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The operations that sell a domain: availability, registration, transfer in, and the check on an order that is still
/// being worked on. Every one reads what the account holds first, and an order also reads the status of its workflow,
/// which exists before the registration shows, so a repeat after a lost or timed out answer never buys the same thing
/// twice. Cloudflare has no renewal call, so renewal is not here.
/// </summary>
internal sealed class CloudflareOrderOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Reads what the account holds before an operation changes it.</summary>
    private readonly CloudflareDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="CloudflareOrderOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    /// <param name="loader">Reads what the account holds before an operation changes it.</param>
    public CloudflareOrderOperations(ICloudflareApi api, CloudflareDomainLoader loader)
    {
        _api = api;
        _loader = loader;
    }

    /// <summary>Checks whether a domain name can be registered through the API now.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The availability, or a refusal: top level domain not supported for an extension the API does not sell, and
    /// domain unavailable for a name that cannot be a domain. A taken name and a premium one are not available.
    /// </returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return CloudflareOutcomes.Denied<RegistrarAvailability>();
        }

        if (CloudflareDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.DomainUnavailable);
        }

        var reply = await _api.CheckAvailabilityAsync(connection, domain, ct);
        if (reply.Refusal is { } refusal)
        {
            return CloudflareOutcomes.Refused<RegistrarAvailability>(refusal);
        }

        if (reply.Value.Reason is not { } reason)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(new RegistrarAvailability(true));
        }

        var refused = CloudflareOutcomes.RegistrationReasonOf(reason);
        if (refused != RegistrarRefusalReason.DomainUnavailable)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(refused);
        }

        // Cloudflare does not register a premium name through the API, so it stays not available; the reason and the
        // price are only what the host may show.
        return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(
            new RegistrarAvailability(false)
            {
                Reason = CloudflareOutcomes.AvailabilityReasonOf(reason),
                PremiumPrice = reply.Value.PremiumPrice,
            });
    }

    /// <summary>Registers a domain, unless the account already holds it.</summary>
    /// <param name="context">The account, the name, the period, the options and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, <c>AlreadyApplied</c> for a domain the account holds or one whose registration is under way, or a
    /// refusal; top level domain not supported for an extension whose registration schema asks for registry specific
    /// contact values or acknowledgements, which the plugin does not send, and for an order that carries registry
    /// attributes, which it cannot send either. The name servers and the role contacts of the context are not sent:
    /// every domain at Cloudflare Registrar uses Cloudflare's own name servers, and the registrant is the only contact
    /// the API takes from a caller.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or the registration workflow failed with a reason the API does not
    /// document; whether money was spent is then not known.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return CloudflareOutcomes.Denied<RegistrarOrder>();
        }

        if (CloudflareDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return Refused(RegistrarRefusalReason.DomainUnavailable);
        }

        if (context.Years is < CloudflareLimits.MinYears or > CloudflareLimits.MaxYears)
        {
            return Refused(RegistrarRefusalReason.Other);
        }

        if (!CloudflareContacts.IsComplete(context.Contact))
        {
            return Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (RefuseExtendedAttributes(context.ExtendedAttributes) is { } carried)
        {
            return carried;
        }

        if (await AnswerFromHeldAsync(connection, domain, CloudflareWorkflowKind.Registration, ct) is { } held)
        {
            return held;
        }

        var check = await _api.CheckAvailabilityAsync(connection, domain, ct);
        if (check.Refusal is { } checkRefusal)
        {
            return CloudflareOutcomes.Refused<RegistrarOrder>(checkRefusal);
        }

        if (check.Value.Reason is { } reason)
        {
            return Refused(CloudflareOutcomes.RegistrationReasonOf(reason));
        }

        if (await RefuseUnsupportedExtensionAsync(connection, domain, ct) is { } unsupported)
        {
            return unsupported;
        }

        var registration = new CloudflareRegistration(
            domain,
            context.Years,
            context.WhoisPrivacy,
            context.AutoRenew,
            context.Contact);
        var reply = await _api.RegisterAsync(connection, registration, ct);
        return reply.Refusal is { } refusal
            ? CloudflareOutcomes.Refused<RegistrarOrder>(refusal)
            : Ordered(CloudflareOperations.Register, domain, reply.Value);
    }

    /// <summary>Starts an incoming transfer, unless the account already holds the domain.</summary>
    /// <param name="context">The account, the name, the authorization code and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, <c>AlreadyApplied</c> for a transfer under way or done, <c>NotSupported</c> in test mode, or a
    /// refusal that a read only transfer check gave for a documented reason, or for an order that carries registry
    /// attributes. A name below <c>.uk</c> needs no authorization code and none is sent for it; every other name
    /// without one is refused. The period of the context is not sent: the transfer call has no term.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, or the transfer workflow failed with a reason the API does not
    /// document.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return CloudflareOutcomes.Denied<RegistrarOrder>();
        }

        if (connection.Environment == CloudflareEnvironment.Sandbox)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotSupported();
        }

        if (CloudflareDomainName.TryParse(context.DomainName) is not { } domain)
        {
            return Refused(RegistrarRefusalReason.DomainUnavailable);
        }

        if (domain.TakesAuthCode && string.IsNullOrWhiteSpace(context.EppCode))
        {
            return Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        if (!CloudflareContacts.IsComplete(context.Contact))
        {
            return Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (RefuseExtendedAttributes(context.ExtendedAttributes) is { } carried)
        {
            return carried;
        }

        if (await AnswerFromHeldAsync(connection, domain, CloudflareWorkflowKind.Transfer, ct) is { } held)
        {
            return held;
        }

        // The registry of a .uk name has no authorization code, so none is sent whatever the host holds.
        var authCode = domain.TakesAuthCode ? context.EppCode.Trim() : null;
        var check = await _api.CheckTransferAsync(connection, domain, authCode, ct);
        if (check.Refusal is { } checkRefusal)
        {
            return CloudflareOutcomes.Refused<RegistrarOrder>(checkRefusal);
        }

        if (!check.Value.IsTransferable)
        {
            return Refused(CloudflareOutcomes.TransferReasonOf(check.Value.Reasons));
        }

        var transfer = new CloudflareTransfer(domain, authCode, context.WhoisPrivacy, context.Contact);
        var reply = await _api.TransferInAsync(connection, transfer, ct);
        return reply.Refusal is { } refusal
            ? CloudflareOutcomes.Refused<RegistrarOrder>(refusal)
            : Ordered(CloudflareOperations.TransferIn, domain, reply.Value);
    }

    /// <summary>Asks whether a registration or a transfer Cloudflare accepted is now active.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, still polling while Cloudflare works; <c>NotFound</c> or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadRegistrationAsync(context.Connection, context.Domain, ct);
        if (loaded.Refusal is { } refusal)
        {
            return CloudflareOutcomes.ValueFailure<RegistrarOrder>(refusal);
        }

        return IsHeld(loaded.Value.Status)
            ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(OrderOf(loaded.Value))
            : Refused(RegistrarRefusalReason.Other);
    }

    /// <summary>Answers an order from what the account holds, when it holds the domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain about to be ordered.</param>
    /// <param name="kind">The kind of workflow the order starts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the order of a domain the account holds, or of one whose workflow is still going
    /// although the registration does not show yet; a refusal when the account holds one that is not active and not on
    /// its way to be, or when a read was refused; and null when the account holds nothing under the name and the order
    /// may go on.
    /// </returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> AnswerFromHeldAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CloudflareWorkflowKind kind,
        CancellationToken ct)
    {
        var held = await _api.GetRegistrationAsync(connection, domain, ct);
        if (held.Refusal is { } refusal)
        {
            return refusal == CloudflareRefusal.NotFound
                ? await AnswerFromWorkflowAsync(connection, domain, kind, ct)
                : CloudflareOutcomes.Refused<RegistrarOrder>(refusal);
        }

        return IsHeld(held.Value.Status)
            ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(OrderOf(held.Value))
            : Refused(RegistrarRefusalReason.Other);
    }

    /// <summary>
    /// Answers an order from the status of its workflow, for a domain whose registration does not show yet: an earlier
    /// attempt whose answer was lost or timed out may still be running.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain about to be ordered.</param>
    /// <param name="kind">The kind of workflow the order starts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with an order that keeps the host polling when the workflow is still going, a refusal when
    /// the read was refused, and null when the domain never had a workflow or the last one is over, so the order may
    /// go on.
    /// </returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> AnswerFromWorkflowAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CloudflareWorkflowKind kind,
        CancellationToken ct)
    {
        var workflow = await _api.GetWorkflowAsync(connection, domain, kind, ct);
        if (workflow.Refusal is { } refusal)
        {
            return refusal == CloudflareRefusal.NotFound ? null : CloudflareOutcomes.Refused<RegistrarOrder>(refusal);
        }

        return workflow.Value.IsUnderWay
            ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                new RegistrarOrder(domain.Name, null, true))
            : null;
    }

    /// <summary>
    /// Refuses a registration the plugin cannot make complete: the registration schema of the extension asks for
    /// registry specific contact values or acknowledgements, and the plugin sends neither.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="domain">The domain about to be registered.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A refusal: top level domain not supported when the schema asks for what the plugin does not send or Cloudflare
    /// does not know the extension, or the refusal of the read; null when the registration may go on.
    /// </returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> RefuseUnsupportedExtensionAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct)
    {
        var extension = await _api.GetExtensionAsync(connection, domain, ct);
        if (extension.Refusal is { } refusal)
        {
            return refusal == CloudflareRefusal.NotFound
                ? Refused(RegistrarRefusalReason.TldNotSupported)
                : CloudflareOutcomes.Refused<RegistrarOrder>(refusal);
        }

        return extension.Value.CanBeRegistered ? null : Refused(RegistrarRefusalReason.TldNotSupported);
    }

    /// <summary>
    /// Refuses an order that carries registry attributes, which the plugin cannot send. The registration call takes
    /// registry specific values as a map whose keys and value types come from the registration schema of the extension,
    /// and the documentation does not describe that schema, so no value is sent on a guess. Dropping them would place
    /// an order the registry can reject or accept with the wrong data, so the order is refused before anything is
    /// bought. The transfer call takes no such values at all.
    /// </summary>
    /// <param name="attributes">The attributes the host sent, by the registry's own key.</param>
    /// <returns>A refusal, top level domain not supported, for attributes; null when there are none.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason>? RefuseExtendedAttributes(
        IReadOnlyDictionary<string, string> attributes)
    {
        return attributes.Count == 0 ? null : Refused(RegistrarRefusalReason.TldNotSupported);
    }

    /// <summary>Tells whether a registration is one the account has, or is about to have.</summary>
    /// <param name="status">The status of the registration.</param>
    /// <returns>
    /// True for an active registration and for one still being registered or transferred; false for an expired,
    /// suspended, redeemable or deleted one, which polling will not turn into an active one.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is not a defined value.</exception>
    private static bool IsHeld(CloudflareDomainStatus status)
    {
        return status switch
        {
            CloudflareDomainStatus.Active => true,
            CloudflareDomainStatus.RegistrationPending => true,
            CloudflareDomainStatus.TransferPending => true,
            CloudflareDomainStatus.Expired => false,
            CloudflareDomainStatus.Suspended => false,
            CloudflareDomainStatus.RedemptionPeriod => false,
            CloudflareDomainStatus.PendingDelete => false,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a Cloudflare status."),
        };
    }

    /// <summary>Builds the order of a registration the account holds.</summary>
    /// <param name="info">What the account holds.</param>
    /// <returns>The order, polling while the registration is pending; the domain name is the reference.</returns>
    private static RegistrarOrder OrderOf(CloudflareDomainInfo info)
    {
        return new RegistrarOrder(info.Name.Name, info.ExpiresAt, info.Status != CloudflareDomainStatus.Active);
    }

    /// <summary>Builds the order of a registration or a transfer Cloudflare accepted.</summary>
    /// <param name="operation">The operation, for the message of an exception.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="workflow">Where the workflow stands.</param>
    /// <returns>The order; it keeps the host polling unless the workflow already succeeded.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The workflow failed. The reason of a failure is not documented, so it is not acted on: the host retries, and the
    /// retry reads the state again.
    /// </exception>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> Ordered(
        string operation,
        CloudflareDomainName domain,
        CloudflareWorkflow workflow)
    {
        if (workflow.State == CloudflareWorkflowState.Failed)
        {
            throw CloudflareUnavailableException.Unexpected(
                operation,
                "the workflow failed for a reason the API does not document");
        }

        var finished = workflow.State == CloudflareWorkflowState.Succeeded;
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
            new RegistrarOrder(domain.Name, workflow.ExpiresAt, !finished));
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> Refused(RegistrarRefusalReason reason)
    {
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }
}
