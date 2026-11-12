using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// Where a registration, a transfer or an update stands. Cloudflare runs each of them as a workflow and answers with
/// its state.
/// </summary>
/// <param name="State">The state of the workflow.</param>
/// <param name="ExpiresAt">
/// When the registration ends, as the finished registration the workflow carries says, or null while the workflow has
/// not produced one.
/// </param>
internal sealed record CloudflareWorkflow(CloudflareWorkflowState State, DateTimeOffset? ExpiresAt);
