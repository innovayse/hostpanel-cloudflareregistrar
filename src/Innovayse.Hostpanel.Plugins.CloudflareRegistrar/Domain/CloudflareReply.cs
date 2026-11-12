using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The answer to a call that changes something and answers nothing the plugin reads.</summary>
internal sealed class CloudflareReply
{
    /// <summary>The reply of a change Cloudflare accepted.</summary>
    public static readonly CloudflareReply Accepted = new(null);

    /// <summary>Initializes a new instance of the <see cref="CloudflareReply"/> class.</summary>
    /// <param name="refusal">Why Cloudflare refused, or null when it accepted.</param>
    private CloudflareReply(CloudflareRefusal? refusal)
    {
        Refusal = refusal;
    }

    /// <summary>Gets why Cloudflare refused, or null when it accepted.</summary>
    public CloudflareRefusal? Refusal { get; }

    /// <summary>Builds the reply of a change Cloudflare refused.</summary>
    /// <param name="refusal">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static CloudflareReply Refused(CloudflareRefusal refusal)
    {
        return new CloudflareReply(refusal);
    }
}
