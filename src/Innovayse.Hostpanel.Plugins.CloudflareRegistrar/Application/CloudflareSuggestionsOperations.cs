using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// Domain name suggestions from the search of the Registrar API. Cloudflare answers from cached data, so the names are
/// a starting point and the registration still runs its own check. A premium name is not offered, because the API does
/// not register it. It only reads, so a repeat is safe.
/// </summary>
internal sealed class CloudflareSuggestionsOperations
{
    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Initializes a new instance of the <see cref="CloudflareSuggestionsOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    public CloudflareSuggestionsOperations(ICloudflareApi api)
    {
        _api = api;
    }

    /// <summary>Asks Cloudflare for names that match a term.</summary>
    /// <param name="context">The account, the term, the extensions wanted and the most names wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// At most the limit of names that can be registered, only in the extensions asked for when any were (Cloudflare is
    /// asked for the limit and the extensions are applied to what it returns, so fewer names can come back); an empty list
    /// when there are none; <c>NotSupported</c> in test mode, where the search is not available; other for a term that
    /// is empty or too long, which is never sent; or a refusal.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">Cloudflare did not give a usable answer.</exception>
    public async Task<ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>> GetSuggestionsAsync(
        RegistrarSuggestionsContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return CloudflareOutcomes.Denied<IReadOnlyList<RegistrarSuggestion>>();
        }

        if (connection.Environment == CloudflareEnvironment.Sandbox)
        {
            return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.NotSupported();
        }

        var term = context.Query.Trim();
        if (term.Length is 0 or > CloudflareLimits.MaxNameLength || context.Limit < CloudflareLimits.MinSuggestions)
        {
            return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.Other);
        }

        var reply = await _api.SearchAsync(connection, term, context.Limit, ct);
        if (reply.Refusal is { } refusal)
        {
            return CloudflareOutcomes.Refused<IReadOnlyList<RegistrarSuggestion>>(refusal);
        }

        IReadOnlyList<RegistrarSuggestion> suggestions = reply.Value
            .Where(name => context.Tlds.Count == 0 || context.Tlds.Contains(name.Extension, StringComparer.Ordinal))
            .Take(context.Limit)
            .Select(name => new RegistrarSuggestion(name.Name, null))
            .ToList();
        return ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason>.Done(suggestions);
    }
}
