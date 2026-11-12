using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the status of a workflow Cloudflare returned into the plugin's type. The state must be one of the documented
/// list and must agree with the <c>completed</c> flag, which is true exactly for a terminal state; an answer that does
/// not is not guessed at, it throws.
/// </summary>
internal static class CloudflareWorkflowReader
{
    /// <summary>Reads a workflow.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="wire">The workflow as Cloudflare wrote it.</param>
    /// <returns>
    /// The workflow. A succeeded workflow carries the expiry of the finished registration when the answer holds one.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The state is missing or not documented, the completed flag is missing, or the two disagree.
    /// </exception>
    public static CloudflareWorkflow Read(string operation, CloudflareWorkflowWire wire)
    {
        var state = CloudflareWords.StateOf(wire.State)
            ?? throw Unexpected(operation, "the workflow has a state that is not documented");
        var completed = wire.Completed
            ?? throw Unexpected(operation, "the workflow does not say whether it is complete");
        var terminal = state is CloudflareWorkflowState.Succeeded or CloudflareWorkflowState.Failed;
        if (completed != terminal)
        {
            throw Unexpected(operation, "the workflow state and its completed flag disagree");
        }

        var expiresAt = state == CloudflareWorkflowState.Succeeded ? wire.Context?.Registration?.ExpiresAt : null;
        return new CloudflareWorkflow(state, expiresAt);
    }

    /// <summary>Builds the exception for an answer that is not what the documentation describes.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="detail">A fixed phrase that says what was wrong.</param>
    /// <returns>The exception.</returns>
    private static CloudflareUnavailableException Unexpected(string operation, string detail)
    {
        return new CloudflareUnavailableException(operation, CloudflareFailureKind.Unexpected, detail: detail);
    }
}
