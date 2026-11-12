using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The operations on a domain that the Registrar API has no call for. Each one reads the registration first, so a
/// domain the account does not hold is answered as not found, as the registrar contract of the SDK asks, and an
/// operation Cloudflare lacks is answered as not supported only for a domain the account does hold.
/// </summary>
internal sealed class CloudflareUnsupportedOperations
{
    /// <summary>Reads what the account holds before an operation answers.</summary>
    private readonly CloudflareDomainLoader _loader;

    /// <summary>Initializes a new instance of the <see cref="CloudflareUnsupportedOperations"/> class.</summary>
    /// <param name="loader">Reads what the account holds before an operation answers.</param>
    public CloudflareUnsupportedOperations(CloudflareDomainLoader loader)
    {
        _loader = loader;
    }

    /// <summary>Answers an operation that reads or orders a value and that Cloudflare does not have.</summary>
    /// <typeparam name="T">The value the operation would answer.</typeparam>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> or a refusal of the read, otherwise <c>NotSupported</c>.</returns>
    public async Task<ValueResult<T, RegistrarRefusalReason>> ValueAsync<T>(
        RegistrarConnection connection,
        RegistrarDomain domain,
        CancellationToken ct)
        where T : class
    {
        var loaded = await _loader.LoadRegistrationAsync(connection, domain, ct);
        return loaded.Refusal is { } refusal
            ? CloudflareOutcomes.ValueFailure<T>(refusal)
            : ValueResult<T, RegistrarRefusalReason>.NotSupported();
    }

    /// <summary>Answers an operation that changes something and that Cloudflare does not have.</summary>
    /// <param name="connection">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> or a refusal of the read, otherwise <c>NotSupported</c>.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> ActionAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        var loaded = await _loader.LoadRegistrationAsync(connection, domain, ct);
        return loaded.Refusal is { } refusal
            ? CloudflareOutcomes.ActionFailure(refusal)
            : OperationResult<RegistrarRefusalReason>.NotSupported();
    }
}
