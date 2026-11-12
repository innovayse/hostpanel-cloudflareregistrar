namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>The kinds of workflow whose status Cloudflare answers on its own address.</summary>
internal enum CloudflareWorkflowKind
{
    /// <summary>The registration of a domain (<c>registration-status</c>).</summary>
    Registration = 1,

    /// <summary>The incoming transfer of a domain (<c>transfer-in-status</c>).</summary>
    Transfer = 2,

    /// <summary>The update of a registration (<c>update-status</c>).</summary>
    Update = 3,
}
