using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The list of the domains the account holds, one page of Cloudflare's own cursor paging per call, for the host to
/// import from. It only reads, so a repeat is safe, and following the cursor to its end gives every registration once.
/// </summary>
internal sealed class CloudflareDomainListOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Initializes a new instance of the <see cref="CloudflareDomainListOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    public CloudflareDomainListOperations(ICloudflareApi api)
    {
        _api = api;
    }

    /// <summary>Reads one page of the registrations of the account.</summary>
    /// <param name="context">The account and the cursor of the page wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page, with the cursor of the next one unless this is the last; <c>AccessDenied</c> for an account that is
    /// not configured or a token Cloudflare refuses; other for a cursor that cannot be one, which is never sent.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return CloudflareOutcomes.Denied<RegistrarDomainPage>();
        }

        if (context.Cursor is { } cursor
            && (string.IsNullOrWhiteSpace(cursor) || cursor.Length > CloudflareLimits.MaxCursorLength))
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var reply = await _api.ListRegistrationsAsync(connection, context.Cursor, CloudflareLimits.ListPageSize, ct);
        if (reply.Refusal is { } refusal)
        {
            return CloudflareOutcomes.Refused<RegistrarDomainPage>(refusal);
        }

        var domains = reply.Value.Registrations
            .Select(info => new RegistrarListedDomain(
                new RegistrarDomain(info.Name.Name, info.Name.Name),
                info.ExpiresAt))
            .ToList();
        return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(
            new RegistrarDomainPage(domains, reply.Value.NextCursor));
    }
}
