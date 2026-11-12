namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>The state of a registration, transfer or update workflow, one value for each documented word.</summary>
internal enum CloudflareWorkflowState
{
    /// <summary>The workflow awaits processing (<c>pending</c>).</summary>
    Pending = 1,

    /// <summary>Processing started (<c>in_progress</c>).</summary>
    InProgress = 2,

    /// <summary>The workflow waits for an action of the user (<c>action_required</c>).</summary>
    ActionRequired = 3,

    /// <summary>A third party, such as the registry or the losing registrar, holds it (<c>blocked</c>).</summary>
    Blocked = 4,

    /// <summary>The operation completed (<c>succeeded</c>).</summary>
    Succeeded = 5,

    /// <summary>The operation failed (<c>failed</c>).</summary>
    Failed = 6,
}
