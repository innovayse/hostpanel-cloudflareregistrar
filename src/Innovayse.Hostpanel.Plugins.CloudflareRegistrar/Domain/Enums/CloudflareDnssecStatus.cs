namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>Where DNSSEC stands for a zone, one value for each documented status word.</summary>
internal enum CloudflareDnssecStatus
{
    /// <summary>DNSSEC is on and Cloudflare publishes its signing key (<c>active</c>).</summary>
    Active = 1,

    /// <summary>DNSSEC was asked for and is being set up (<c>pending</c>).</summary>
    Pending = 2,

    /// <summary>DNSSEC is off (<c>disabled</c>).</summary>
    Disabled = 3,

    /// <summary>DNSSEC is being switched off (<c>pending-disabled</c>).</summary>
    PendingDisabled = 4,

    /// <summary>Cloudflare reports a fault with DNSSEC (<c>error</c>).</summary>
    Error = 5,
}
