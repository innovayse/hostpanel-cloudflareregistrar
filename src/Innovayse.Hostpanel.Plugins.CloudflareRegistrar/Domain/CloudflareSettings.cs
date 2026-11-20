using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The settings the administrator saves for the plugin, named as <c>plugin.json</c> names them. The host turns them
/// into a <see cref="RegistrarConnection"/> for every registrar call; the one call that carries no connection, the
/// status of the plugin, builds it here the same way.
/// </summary>
internal static class CloudflareSettings
{
    /// <summary>The key of the account identifier, which the host hands over as the account name.</summary>
    public const string AccountIdKey = "api_username";

    /// <summary>The key of the API token, which the host hands over as the API key.</summary>
    public const string ApiTokenKey = "api_key";

    /// <summary>The key of the switch that selects the Registrar sandbox.</summary>
    public const string TestModeKey = "test_mode";

    /// <summary>The text a boolean setting holds when it is on.</summary>
    public const string TrueText = "true";

    /// <summary>Builds the connection from the saved settings.</summary>
    /// <param name="read">Reads a saved setting by its key; null when the setting is not saved.</param>
    /// <returns>
    /// The connection, with no address and no client address, and the sandbox only when the switch is on.
    /// </returns>
    public static RegistrarConnection ToConnection(Func<string, string?> read)
    {
        return new RegistrarConnection(
            read(AccountIdKey),
            read(ApiTokenKey),
            null,
            null,
            string.Equals(read(TestModeKey), TrueText, StringComparison.OrdinalIgnoreCase));
    }
}
