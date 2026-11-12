using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to Cloudflare, in the plugin's own types. A refusal Cloudflare gives is a refusal in the
/// reply; an answer the plugin cannot trust, a limit, a failure or a missed deadline throws
/// <see cref="CloudflareUnavailableException"/>, and the host retries.
/// </summary>
internal interface ICloudflareApi
{
    /// <summary>Reads one registration of the account.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The registration, or the refusal; not found for a domain the account does not hold.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareDomainInfo>> GetRegistrationAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct);

    /// <summary>Asks whether a domain can be registered through the API now.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the check says about the name, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareAvailability>> CheckAvailabilityAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct);

    /// <summary>Asks whether a domain can be transferred in now. Read only; it spends nothing.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="authCode">
    /// The authorization code of the losing registrar, or null for a name whose extension has none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the check says about the domain, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareTransferCheck>> CheckTransferAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        string? authCode,
        CancellationToken ct);

    /// <summary>Reads what the registration schema of the extension of a domain asks of the caller.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name, whose extension is asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the schema asks for, or the refusal; not found for an extension Cloudflare does not know.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareExtension>> GetExtensionAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct);

    /// <summary>
    /// Reads where the workflow of a registration, a transfer or an update stands, so an order whose answer was lost
    /// or timed out is found before it is placed again.
    /// </summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="kind">The kind of workflow.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the latest workflow of that kind stands, or not found when the domain never had one.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareWorkflow>> GetWorkflowAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CloudflareWorkflowKind kind,
        CancellationToken ct);

    /// <summary>Starts the registration of a domain.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="registration">The registration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the registration stands, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, so whether money was spent is not known.
    /// </exception>
    Task<CloudflareReply<CloudflareWorkflow>> RegisterAsync(
        CloudflareConnection connection,
        CloudflareRegistration registration,
        CancellationToken ct);

    /// <summary>Starts an incoming transfer.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the transfer stands, or the refusal. A refusal means nothing was bought.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// Cloudflare did not give a usable answer, so whether money was spent is not known.
    /// </exception>
    Task<CloudflareReply<CloudflareWorkflow>> TransferInAsync(
        CloudflareConnection connection,
        CloudflareTransfer transfer,
        CancellationToken ct);

    /// <summary>Switches the automatic renewal of a registration.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="enabled">Whether Cloudflare should renew the domain by itself.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the update stands, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareWorkflow>> SetAutoRenewAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        bool enabled,
        CancellationToken ct);

    /// <summary>Reads the first registration of the account, to see whether the token is accepted.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply> ListRegistrationsAsync(CloudflareConnection connection, CancellationToken ct);

    /// <summary>Finds the DNS zone of a domain in the account.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The zone, or the refusal; not found for a domain that has no zone in the account.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<CloudflareZone>> GetZoneAsync(
        CloudflareConnection connection,
        CloudflareDomainName domain,
        CancellationToken ct);

    /// <summary>Reads the records of a zone that the plugin can represent.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="like">A record that narrows the read to its type and name, or null for the whole zone.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, each with the identifier Cloudflare gave it, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply<IReadOnlyList<RegistrarDnsRecord>>> GetRecordsAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        RegistrarDnsRecord? like,
        CancellationToken ct);

    /// <summary>Adds a record to a zone.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply> AddRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        RegistrarDnsRecord record,
        CancellationToken ct);

    /// <summary>Replaces the type, name, value, time to live and priority of a record.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="recordId">The identifier Cloudflare gave the record.</param>
    /// <param name="record">What the record should be.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply> UpdateRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        string recordId,
        RegistrarDnsRecord record,
        CancellationToken ct);

    /// <summary>Removes a record from a zone.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="recordId">The identifier Cloudflare gave the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Accepted, or the refusal.</returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    Task<CloudflareReply> DeleteRecordAsync(
        CloudflareConnection connection,
        CloudflareZone zone,
        string recordId,
        CancellationToken ct);
}
