using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The answer to a call that reads something, or that starts work and answers where it stands.</summary>
/// <typeparam name="T">What the call reads.</typeparam>
internal sealed class CloudflareReply<T>
    where T : class
{
    /// <summary>What the call read, or null when Cloudflare refused.</summary>
    private readonly T? _value;

    /// <summary>Initializes a new instance of the <see cref="CloudflareReply{T}"/> class.</summary>
    /// <param name="value">What the call read, or null when it was refused.</param>
    /// <param name="refusal">Why Cloudflare refused, or null when it answered.</param>
    private CloudflareReply(T? value, CloudflareRefusal? refusal)
    {
        _value = value;
        Refusal = refusal;
    }

    /// <summary>Gets why Cloudflare refused, or null when it answered.</summary>
    public CloudflareRefusal? Refusal { get; }

    /// <summary>Gets what the call read. Ask only after <see cref="Refusal"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The call was refused, so it read nothing.</exception>
    public T Value => _value ?? throw new InvalidOperationException("A refused call read nothing.");

    /// <summary>Builds the reply of a call Cloudflare answered.</summary>
    /// <param name="value">What it read.</param>
    /// <returns>The reply.</returns>
    public static CloudflareReply<T> Answered(T value)
    {
        return new CloudflareReply<T>(value, null);
    }

    /// <summary>Builds the reply of a call Cloudflare refused.</summary>
    /// <param name="refusal">Why it refused.</param>
    /// <returns>The reply.</returns>
    public static CloudflareReply<T> Refused(CloudflareRefusal refusal)
    {
        return new CloudflareReply<T>(null, refusal);
    }
}
