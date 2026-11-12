using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>The operation about the account: whether the host can reach Cloudflare with the saved token.</summary>
internal sealed class CloudflareAccountOperations
{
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
}
