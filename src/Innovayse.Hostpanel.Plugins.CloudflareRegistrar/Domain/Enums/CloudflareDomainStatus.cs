namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>The status of a registration, one value for each word of the documented list.</summary>
internal enum CloudflareDomainStatus
{
    /// <summary>The domain operates with an active registration (<c>active</c>).</summary>
    Active = 1,

    /// <summary>The registration is still in progress (<c>registration_pending</c>).</summary>
    RegistrationPending = 2,

    /// <summary>A transfer in is in progress (<c>transfer_pending</c>).</summary>
    TransferPending = 3,

    /// <summary>The registration expired (<c>expired</c>).</summary>
    Expired = 4,

    /// <summary>The registry suspended the domain (<c>suspended</c>).</summary>
    Suspended = 5,

    /// <summary>The domain entered the redemption grace period (<c>redemption_period</c>).</summary>
    RedemptionPeriod = 6,

    /// <summary>The registry scheduled the domain for deletion (<c>pending_delete</c>).</summary>
    PendingDelete = 7,
}
