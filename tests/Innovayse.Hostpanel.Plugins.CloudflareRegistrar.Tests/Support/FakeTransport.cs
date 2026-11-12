using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// The host's transport, stood in for by a client over an in-process handler, so no test touches a network.
/// </summary>
internal sealed class FakeTransport : IPanelTransport
{
    /// <summary>The handler every client sends through.</summary>
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes a new instance of the <see cref="FakeTransport"/> class.</summary>
    /// <param name="handler">The handler that answers every request.</param>
    public FakeTransport(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(_handler, false);
    }
}
