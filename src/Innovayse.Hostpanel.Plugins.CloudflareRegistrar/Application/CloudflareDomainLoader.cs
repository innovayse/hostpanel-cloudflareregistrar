using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// Reads the state Cloudflare holds before an operation changes it. Every change starts here, so a repeat finds the
/// work already done and is answered as such, and a domain the account does not hold is told apart from a refusal.
/// </summary>
internal sealed class CloudflareDomainLoader
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Initializes a new instance of the <see cref="CloudflareDomainLoader"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    public CloudflareDomainLoader(ICloudflareApi api)
    {
        _api = api;
    }

    /// <summary>Reads what the account holds for a domain.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The registration, or the refusal: access denied for an account that is not configured, not found for a name
    /// that cannot be a domain or a domain the account does not hold, or the refusal of Cloudflare.
    /// </returns>
    public Task<CloudflareLoaded<CloudflareDomainInfo>> LoadRegistrationAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        return LoadAsync(raw, domain, (connection, name) => _api.GetRegistrationAsync(connection, name, ct));
    }

    /// <summary>Finds the DNS zone Cloudflare holds for a domain.</summary>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The zone, or the refusal, as for <see cref="LoadRegistrationAsync"/>. The zone API has no sandbox, so an account
    /// in test mode is refused before anything is sent.
    /// </returns>
    public Task<CloudflareLoaded<CloudflareZone>> LoadZoneAsync(
        RegistrarConnection raw,
        RegistrarDomain domain,
        CancellationToken ct)
    {
        return LoadAsync(
            raw,
            domain,
            (connection, name) => connection.Environment == CloudflareEnvironment.Sandbox
                ? Task.FromResult(CloudflareReply<CloudflareZone>.Refused(CloudflareRefusal.NoSandbox))
                : _api.GetZoneAsync(connection, name, ct));
    }

    /// <summary>Checks the account and the name, and then reads what the account holds with the given call.</summary>
    /// <typeparam name="T">What the call reads.</typeparam>
    /// <param name="raw">The account as the host hands it over.</param>
    /// <param name="domain">The domain the host names.</param>
    /// <param name="read">Reads from Cloudflare with the checked account and the checked name.</param>
    /// <returns>What was read, or the refusal.</returns>
    private static async Task<CloudflareLoaded<T>> LoadAsync<T>(
        RegistrarConnection raw,
        RegistrarDomain domain,
        Func<CloudflareConnection, CloudflareDomainName, Task<CloudflareReply<T>>> read)
        where T : class
    {
        if (CloudflareConnection.TryCreate(raw) is not { } connection)
        {
            return CloudflareLoaded<T>.Failed(CloudflareRefusal.AccessDenied);
        }

        if (CloudflareDomainName.TryParse(domain.Name) is not { } name)
        {
            return CloudflareLoaded<T>.Failed(CloudflareRefusal.NotFound);
        }

        var reply = await read(connection, name);
        return reply.Refusal is { } refusal
            ? CloudflareLoaded<T>.Failed(refusal)
            : CloudflareLoaded<T>.Found(connection, name, reply.Value);
    }
}
