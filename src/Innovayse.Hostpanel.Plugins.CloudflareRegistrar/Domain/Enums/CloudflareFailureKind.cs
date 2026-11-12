namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>Why Cloudflare gave no answer the plugin can act on.</summary>
internal enum CloudflareFailureKind
{
    /// <summary>Cloudflare limited the rate of the calls (429).</summary>
    RateLimited = 1,

    /// <summary>Cloudflare failed to serve the call (5xx).</summary>
    ServerError = 2,

    /// <summary>The transport could not reach Cloudflare, or the answer broke off while it was read.</summary>
    Unreachable = 3,

    /// <summary>The call did not finish before the deadline.</summary>
    TimedOut = 4,

    /// <summary>The answer is longer than the limit, announced or found while it was read.</summary>
    TooLarge = 5,

    /// <summary>The answer did not come from the host, scheme and port of the API.</summary>
    RedirectedAway = 6,

    /// <summary>The answer is not what the documentation describes, or the refusal is not one to act on.</summary>
    Unexpected = 7,
}
