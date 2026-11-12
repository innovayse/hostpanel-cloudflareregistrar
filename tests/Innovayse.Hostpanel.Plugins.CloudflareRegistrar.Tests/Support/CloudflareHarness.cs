using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// The plugin wired to a fake Cloudflare exactly as the host wires it, with a clock the test moves, and the connection,
/// registrations and contexts the tests need. Nothing here is mocked: the plugin and its client are real.
/// </summary>
internal sealed class CloudflareHarness
{
    /// <summary>The identifier of the account the fake serves. Made up.</summary>
    public const string AccountId = "023e105f4ecef8ad9ca31a8372d0c353";

    /// <summary>The API token of the account the fake accepts. Made up.</summary>
    public const string Token = "test-token-0001";

    /// <summary>The moment the clock of the plugin shows.</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    /// <summary>The longest a call may take in the harness; the clock must be advanced past it to miss it.</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>Initializes a new instance of the <see cref="CloudflareHarness"/> class.</summary>
    public CloudflareHarness()
    {
        Time = new FakeTimeProvider(Now);
        Server = new FakeCloudflareServer(AccountId, Token);
        Logger = new RecordingLogger<CloudflareRegistrarPlugin>();
        Plugin = new CloudflareRegistrarPlugin(
            new ConfigurationBuilder().Build(),
            Logger,
            new FakeTransport(Server),
            Deadline,
            Time);
    }

    /// <summary>Gets the clock of the plugin, which shows <see cref="Now"/> until a test advances it.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>Gets the fake Cloudflare.</summary>
    public FakeCloudflareServer Server { get; }

    /// <summary>Gets the logger the plugin writes to.</summary>
    public RecordingLogger<CloudflareRegistrarPlugin> Logger { get; }

    /// <summary>Gets the plugin under test.</summary>
    public CloudflareRegistrarPlugin Plugin { get; }

    /// <summary>Builds the account the way the host hands it over.</summary>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Connection(bool testMode = false)
    {
        return new RegistrarConnection(AccountId, Token, null, null, testMode);
    }

    /// <summary>Builds the account in the checked form the client works with.</summary>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The checked connection.</returns>
    /// <exception cref="InvalidOperationException">
    /// The test account is not usable, which would be a fault of the test.
    /// </exception>
    public static CloudflareConnection CheckedConnection(bool testMode = false)
    {
        return CloudflareConnection.TryCreate(Connection(testMode))
            ?? throw new InvalidOperationException("The test account is not usable.");
    }

    /// <summary>Builds a domain the way the host names it.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The domain, with the name as its reference.</returns>
    public static RegistrarDomain DomainOf(string name)
    {
        return new RegistrarDomain(name, name);
    }

    /// <summary>Builds the context of an operation on one domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext ContextOf(string name, bool testMode = false)
    {
        return new RegistrarDomainContext(Connection(testMode), DomainOf(name));
    }

    /// <summary>Puts a registration in the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="setup">Changes the registration before it is stored, or null.</param>
    /// <returns>The registration, which the test may change further.</returns>
    public FakeRegistration Hold(string name, Action<FakeRegistration>? setup = null)
    {
        var registration = new FakeRegistration();
        setup?.Invoke(registration);
        Server.Hold(name, registration);
        return registration;
    }
}
