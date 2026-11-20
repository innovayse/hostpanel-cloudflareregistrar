using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The operations about the account: whether the host can reach Cloudflare with the saved token, and the status the
/// Integrations page shows for it.
/// </summary>
internal sealed class CloudflareAccountOperations
{
    /// <summary>The detail of a status whose account identifier or token is missing or not usable.</summary>
    private const string NotConfiguredDetail = "The account identifier or the API token is missing or not usable.";

    /// <summary>The detail of a status whose token Cloudflare refused.</summary>
    private const string AuthenticationFailedDetail = "Cloudflare refused the API token.";

    /// <summary>The detail of a status for a Cloudflare that did not give a usable answer.</summary>
    private const string UnreachableDetail = "Cloudflare could not be reached.";

    /// <summary>The calls to Cloudflare.</summary>
    private readonly ICloudflareApi _api;

    /// <summary>Where a failed test is recorded, by kind only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CloudflareAccountOperations"/> class.</summary>
    /// <param name="api">The calls to Cloudflare.</param>
    /// <param name="logger">Where a failed test is recorded.</param>
    public CloudflareAccountOperations(ICloudflareApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>
    /// Tests the connection. A Cloudflare that cannot be reached is the answer this operation exists to give, so it is
    /// an outcome here and not an exception; a cancelled call still throws.
    /// </summary>
    /// <param name="context">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Connected when Cloudflare accepts the token for the account, not configured when the account identifier or the
    /// token is missing or malformed, authentication failed when Cloudflare refuses the token, otherwise unreachable.
    /// No version or count is made up.
    /// </returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        if (CloudflareConnection.TryCreate(context.Connection) is not { } connection)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var reply = await _api.ListRegistrationsAsync(connection, ct);
            if (reply.Refusal is null)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            return PanelConnectionTestResult.Failed(
                reply.Refusal == CloudflareRefusal.AccessDenied
                    ? PanelConnectionOutcome.AuthenticationFailed
                    : PanelConnectionOutcome.Unreachable);
        }
        catch (CloudflareUnavailableException exception)
        {
            // Only the kind is logged: it already says what went wrong, and nothing else may reach the log line.
            _logger.LogWarning("The Cloudflare connection test failed: {Kind}.", exception.Kind);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>
    /// Reports how well the plugin works for the saved account: the connection test, read as a health. The detail
    /// names the outcome and nothing else, so no token and no answer of Cloudflare reaches the Integrations page.
    /// </summary>
    /// <param name="connection">The account as the saved settings describe it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Healthy when Cloudflare accepts the token, otherwise unavailable with the reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The connection test answered an outcome this code does not know.
    /// </exception>
    public async Task<PluginStatusReport> GetStatusAsync(RegistrarConnection connection, CancellationToken ct)
    {
        var test = await TestConnectionAsync(new RegistrarTestConnectionContext(connection), ct);
        return test.Outcome switch
        {
            PanelConnectionOutcome.Connected => new PluginStatusReport(PluginHealth.Healthy),
            PanelConnectionOutcome.NotConfigured => new PluginStatusReport(
                PluginHealth.Unavailable,
                NotConfiguredDetail),
            PanelConnectionOutcome.AuthenticationFailed => new PluginStatusReport(
                PluginHealth.Unavailable,
                AuthenticationFailedDetail),
            PanelConnectionOutcome.Unreachable => new PluginStatusReport(PluginHealth.Unavailable, UnreachableDetail),
            _ => throw new ArgumentOutOfRangeException(nameof(connection), test.Outcome, "Not a known outcome."),
        };
    }
}
