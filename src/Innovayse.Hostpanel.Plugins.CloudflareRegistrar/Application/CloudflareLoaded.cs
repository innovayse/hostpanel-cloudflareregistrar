using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// What an operation reads from Cloudflare before it changes anything: the checked account, the checked domain name and
/// what the account holds for it, or the refusal that stopped the read. The refusal and the value are taken from the
/// <see cref="CloudflareReply{T}"/> it wraps, so that shape is written once.
/// </summary>
/// <typeparam name="T">What was read.</typeparam>
internal sealed class CloudflareLoaded<T>
    where T : class
{
    /// <summary>The checked account, or null when the read failed.</summary>
    private readonly CloudflareConnection? _connection;

    /// <summary>The checked domain name, or null when the read failed.</summary>
    private readonly CloudflareDomainName? _name;

    /// <summary>What Cloudflare answered, or why the read was refused.</summary>
    private readonly CloudflareReply<T> _reply;

    /// <summary>Initializes a new instance of the <see cref="CloudflareLoaded{T}"/> class.</summary>
    /// <param name="connection">The checked account, or null.</param>
    /// <param name="name">The checked domain name, or null.</param>
    /// <param name="reply">What Cloudflare answered, or why the read was refused.</param>
    private CloudflareLoaded(CloudflareConnection? connection, CloudflareDomainName? name, CloudflareReply<T> reply)
    {
        _connection = connection;
        _name = name;
        _reply = reply;
    }

    /// <summary>Gets why the read failed, or null when it worked.</summary>
    public CloudflareRefusal? Refusal => _reply.Refusal;

    /// <summary>Gets the checked account. Ask only after <see cref="Refusal"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public CloudflareConnection Connection => _connection ?? throw NothingLoaded();

    /// <summary>Gets the checked domain name. Ask only after <see cref="Refusal"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public CloudflareDomainName Name => _name ?? throw NothingLoaded();

    /// <summary>Gets what was read. Ask only after <see cref="Refusal"/> turned out to be null.</summary>
    /// <exception cref="InvalidOperationException">The read failed.</exception>
    public T Value => _reply.Value;

    /// <summary>Builds the result of a read that worked.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="name">The checked domain name.</param>
    /// <param name="value">What was read.</param>
    /// <returns>The result.</returns>
    public static CloudflareLoaded<T> Found(CloudflareConnection connection, CloudflareDomainName name, T value)
    {
        return new CloudflareLoaded<T>(connection, name, CloudflareReply<T>.Answered(value));
    }

    /// <summary>Builds the result of a read that failed.</summary>
    /// <param name="refusal">Why it failed.</param>
    /// <returns>The result.</returns>
    public static CloudflareLoaded<T> Failed(CloudflareRefusal refusal)
    {
        return new CloudflareLoaded<T>(null, null, CloudflareReply<T>.Refused(refusal));
    }

    /// <summary>Builds the exception for a member asked of a result that holds nothing.</summary>
    /// <returns>The exception.</returns>
    private static InvalidOperationException NothingLoaded()
    {
        return new InvalidOperationException("The read failed, so there is nothing loaded.");
    }
}
