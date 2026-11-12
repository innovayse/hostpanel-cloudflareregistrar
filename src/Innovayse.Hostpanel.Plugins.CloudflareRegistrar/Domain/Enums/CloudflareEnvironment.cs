namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>
/// The Registrar environment a connection talks to. Both are served by the same host; they differ in the path
/// segment, and a request meant for one must never reach the other.
/// </summary>
internal enum CloudflareEnvironment
{
    /// <summary>The live Registrar, where a registration spends real money.</summary>
    Production = 1,

    /// <summary>The Registrar sandbox, where nothing is registered for real.</summary>
    Sandbox = 2,
}
