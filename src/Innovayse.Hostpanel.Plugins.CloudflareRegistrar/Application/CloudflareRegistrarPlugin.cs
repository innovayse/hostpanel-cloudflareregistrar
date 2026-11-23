using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The Cloudflare Registrar plugin: the entry point named in <c>plugin.json</c>. It implements the domain operations of
/// <see cref="IRegistrarOperationsPlugin"/>, the three optional ones Cloudflare has a call for
/// (<see cref="IRegistrarDomainListPlugin"/>, <see cref="IRegistrarDnssecPlugin"/> and
/// <see cref="IRegistrarSuggestionsPlugin"/>) and, for the Integrations page, <see cref="IPluginStatus"/>, and hands
/// each one to the class that owns it. It is the one place that composes the Infrastructure client, since the host
/// builds the plugin from its configuration and the transport it passes in.
/// </summary>
/// <remarks>
/// <para>
/// One plugin serves one Cloudflare account, which arrives in every call as a <see cref="RegistrarConnection"/>; the
/// plugin keeps no state between calls. A refusal, a domain the account does not hold and an operation Cloudflare lacks
/// are outcomes. The plugin throws only when it does not know what happened. The token, the authorization code, the
/// contact and Cloudflare's own sentences never reach a result, a log line or an exception message.
/// </para>
/// <para>
/// Cloudflare's Registrar API reads registrations, checks and registers names, starts a transfer in and switches the
/// automatic renewal. It has no renewal, no authorization code, no contact, name server, lock or privacy change, and no
/// price list; those answer not supported, after a read that tells a domain the account does not hold. Its list of
/// registrations, its domain search and the DNSSEC of a zone are the three optional operations. The optional
/// interfaces for e-mail forwarding, the DNS management switch, the WHOIS lookup, child name servers, restore and the
/// balance are not implemented, and the manifest does not declare their capabilities.
/// </para>
/// </remarks>
public sealed class CloudflareRegistrarPlugin : RegistrarProviderBase,
    IRegistrarOperationsPlugin,
    IRegistrarDomainListPlugin,
    IRegistrarDnssecPlugin,
    IRegistrarSuggestionsPlugin,
    IPluginStatus
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "cloudflareregistrar";

    /// <summary>The operations that sell a domain.</summary>
    private readonly CloudflareOrderOperations _orders;

    /// <summary>The operations that change or read the settings of a domain.</summary>
    private readonly CloudflareSettingsOperations _settings;

    /// <summary>The DNS operations.</summary>
    private readonly CloudflareDnsOperations _dns;

    /// <summary>The operation about the account.</summary>
    private readonly CloudflareAccountOperations _account;

    /// <summary>The list of the registrations of the account.</summary>
    private readonly CloudflareDomainListOperations _domainList;

    /// <summary>The DNSSEC operations.</summary>
    private readonly CloudflareDnssecOperations _dnssec;

    /// <summary>The domain name suggestions.</summary>
    private readonly CloudflareSuggestionsOperations _suggestions;

    /// <summary>The operations on a domain that Cloudflare has no call for.</summary>
    private readonly CloudflareUnsupportedOperations _unsupported;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the API client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches Cloudflare.</param>
    public CloudflareRegistrarPlugin(
        IConfiguration configuration,
        ILogger<CloudflareRegistrarPlugin> logger,
        IPanelTransport transport)
        : this(configuration, logger, transport, CloudflareLimits.ResponseDeadline, TimeProvider.System)
    {
    }

    /// <summary>Initializes the plugin with the deadline and the clock chosen by the caller.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the API client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches Cloudflare.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline of a call runs on.</param>
    internal CloudflareRegistrarPlugin(
        IConfiguration configuration,
        ILogger<CloudflareRegistrarPlugin> logger,
        IPanelTransport transport,
        TimeSpan deadline,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        var api = new CloudflareApiClient(new CloudflareHttp(transport, deadline, time), logger);
        var loader = new CloudflareDomainLoader(api);
        _orders = new CloudflareOrderOperations(api, loader);
        _settings = new CloudflareSettingsOperations(api, loader);
        _dns = new CloudflareDnsOperations(api, loader);
        _account = new CloudflareAccountOperations(api, logger);
        _domainList = new CloudflareDomainListOperations(api);
        _dnssec = new CloudflareDnssecOperations(api, loader);
        _suggestions = new CloudflareSuggestionsOperations(api);
        _unsupported = new CloudflareUnsupportedOperations(loader);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Registrar API has no renewal call. A registration renews itself when its automatic renewal is on, which
    /// Cloudflare starts about 30 days before the expiry, and the dashboard renews it by hand. So the operation is not
    /// supported; a domain the account does not hold is still answered as not found.
    /// </remarks>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return _unsupported.ValueAsync<RegistrarOrder>(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Registrar API has no call that cancels an incoming transfer, so the operation is not supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _unsupported.ActionAsync(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The API cannot unlock a registration: its update call accepts the automatic renewal only. A domain that is
    /// not locked is answered as applied.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.InitiateOutgoingTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Registrar API shows no authorization code for a registration, so the operation is not supported.
    /// </remarks>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _unsupported.ValueAsync<RegistrarEppCode>(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Every domain at Cloudflare Registrar uses the name servers Cloudflare assigns to its zone, and the API has no
    /// call that changes them, so the operation is not supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _unsupported.ActionAsync(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetAutoRenewAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A domain already in the wanted state is answered as applied. A change is not supported: the update call of the
    /// API accepts the automatic renewal only. The privacy is chosen with the registration or the transfer.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A domain already in the wanted state is answered as applied. A change is not supported: the update call of the
    /// API accepts the automatic renewal only.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetRegistrarLockAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Registrar API shows no contact of a registration, so the operation is not supported.
    /// </remarks>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _unsupported.ValueAsync<RegistrarContact>(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The documentation lists contact updates among the functions the API does not have yet, so the operation is not
    /// supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _unsupported.ActionAsync(context.Connection, context.Domain, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _dns.GetDnsRecordsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        return _dns.AddDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        return _dns.UpdateDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return _dns.DeleteDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Registrar API gives a price for one name at a time, in a domain check, and has no price list of the
    /// extensions, so the operation is not supported.
    /// </remarks>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        return _account.TestConnectionAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        return _domainList.ListDomainsAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Cloudflare generates the signing key and publishes the delegation signer record itself, so the read answers that
    /// record and the change only switches DNSSEC off; see <see cref="CloudflareDnssecOperations"/>.
    /// </remarks>
    public Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _dnssec.GetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// An empty list switches DNSSEC off. The record Cloudflare publishes now is answered as applied, and any other
    /// list is not supported, because the host cannot choose the records of a zone Cloudflare signs.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetDnssecAsync(
        RegistrarDnssecContext context,
        CancellationToken ct)
    {
        return _dnssec.SetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        return _suggestions.GetSuggestionsAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The status carries no connection, so it is built from the saved settings, and it is the connection test read as
    /// a health: healthy when Cloudflare accepts the token, unavailable otherwise.
    /// </remarks>
    public Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        return _account.GetStatusAsync(CloudflareSettings.ToConnection(GetConfig), ct);
    }
}
