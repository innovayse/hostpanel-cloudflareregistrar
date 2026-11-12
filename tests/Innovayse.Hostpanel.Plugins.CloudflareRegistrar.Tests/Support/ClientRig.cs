using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>The real API client over a scripted handler, with the logger it writes to, for tests of the wire.</summary>
internal sealed class ClientRig
{
    /// <summary>Initializes a new instance of the <see cref="ClientRig"/> class.</summary>
    /// <param name="handler">The handler that answers every request.</param>
    public ClientRig(ScriptedHandler handler)
    {
        Handler = handler;
        Time = new FakeTimeProvider(CloudflareHarness.Now);
        Logger = new RecordingLogger<CloudflareApiClient>();
        Client = new CloudflareApiClient(
            new CloudflareHttp(new FakeTransport(handler), CloudflareHarness.Deadline, Time),
            Logger);
    }

    /// <summary>Gets the handler, which holds the requests that were sent.</summary>
    public ScriptedHandler Handler { get; }

    /// <summary>Gets the clock the deadline of every call runs on.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>Gets the logger the client writes to.</summary>
    public RecordingLogger<CloudflareApiClient> Logger { get; }

    /// <summary>Gets the client under test.</summary>
    public CloudflareApiClient Client { get; }

    /// <summary>Gets the account every call of a rig uses.</summary>
    public CloudflareConnection Connection { get; } = CloudflareHarness.CheckedConnection();

    /// <summary>Gets the domain every call of a rig is about.</summary>
    public CloudflareDomainName Domain { get; } =
        CloudflareDomainName.TryParse("example.com") ?? throw new InvalidOperationException("Not a domain name.");

    /// <summary>Builds a rig whose handler answers every request with one status and one body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body as text.</param>
    /// <returns>The rig.</returns>
    public static ClientRig Answering(HttpStatusCode status, string body)
    {
        return new ClientRig(ScriptedHandler.Always(status, body));
    }

    /// <summary>Gets the only request that was sent.</summary>
    /// <returns>The request.</returns>
    public RecordedRequest OnlyRequest()
    {
        return Assert.Single(Handler.Requests);
    }
}
