using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The Cloudflare account a call runs against, checked and ready to use.</summary>
/// <param name="AccountId">The identifier of the account, which goes into the path of every Registrar call.</param>
/// <param name="Token">The API token. Sent in the authorization header and nowhere else.</param>
/// <param name="Environment">The Registrar environment the test mode asked for.</param>
internal sealed record CloudflareConnection(string AccountId, string Token, CloudflareEnvironment Environment)
{
    /// <summary>The path of the API that a saved address may name besides the bare host.</summary>
    private const string ApiPathWithoutSlash = "/client/v4";

    /// <summary>Gets the address every call is built on: always the plain https address of the API.</summary>
    public Uri BaseUri => CloudflareEndpoints.BaseUri;

    /// <summary>
    /// Builds the connection from what the host saved. A connection that cannot be used is refused here, so no call is
    /// sent with half an account, with a header that could carry more than the credential, or to another host.
    /// </summary>
    /// <param name="connection">
    /// The account as the host hands it over. The account identifier arrives as the account name and the token as the
    /// API key.
    /// </param>
    /// <returns>
    /// The connection, or null when the identifier or the token is missing or malformed, or when the saved address is
    /// anything but the https address of the API. The test mode picks the sandbox.
    /// </returns>
    public static CloudflareConnection? TryCreate(RegistrarConnection connection)
    {
        var accountId = connection.AccountName?.Trim();
        var token = connection.ApiKey?.Trim();
        if (accountId is null || token is null || !IsIdentifier(accountId) || !IsToken(token))
        {
            return null;
        }

        if (!IsApiAddress(connection.ApiUrl))
        {
            return null;
        }

        var environment = connection.TestMode ? CloudflareEnvironment.Sandbox : CloudflareEnvironment.Production;
        return new CloudflareConnection(accountId, token, environment);
    }

    /// <summary>Tells whether a text can be the identifier of an account, a zone or a record.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True for 1 to 32 ASCII letters and digits, which can never add a path segment or a query.</returns>
    public static bool IsIdentifier(string text)
    {
        return text.Length is >= CloudflareLimits.MinLength and <= CloudflareLimits.MaxIdentifierLength
            && text.All(char.IsAsciiLetterOrDigit);
    }

    /// <summary>Tells whether a text can be an API token.</summary>
    /// <param name="text">The trimmed text.</param>
    /// <returns>True for 1 to 128 letters, digits, hyphens and underscores.</returns>
    private static bool IsToken(string text)
    {
        return text.Length is >= CloudflareLimits.MinLength and <= CloudflareLimits.MaxCredentialLength
            && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
    }

    /// <summary>
    /// Tells whether a saved address is acceptable. The endpoint is fixed, so an address is only accepted when it names
    /// the API itself and nothing else; it is never used to build a call.
    /// </summary>
    /// <param name="apiUrl">The saved address, or null when none was saved.</param>
    /// <returns>
    /// True for no address, or for the plain https address of the API host on the default port, with no user
    /// information, query or fragment and with the path of the API or no path at all.
    /// </returns>
    private static bool IsApiAddress(string? apiUrl)
    {
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            return true;
        }

        return Uri.TryCreate(apiUrl.Trim(), UriKind.Absolute, out var saved)
            && saved.Scheme == Uri.UriSchemeHttps
            && saved.IsDefaultPort
            && saved.UserInfo.Length == 0
            && saved.Query.Length == 0
            && saved.Fragment.Length == 0
            && string.Equals(saved.Host, CloudflareEndpoints.Host, StringComparison.OrdinalIgnoreCase)
            && saved.AbsolutePath is "/" or ApiPathWithoutSlash or CloudflareEndpoints.ApiPath;
    }

    /// <summary>Prints the record without its secret member, so the generated ToString never reveals it.</summary>
    /// <param name="builder">The builder the generated ToString is assembling.</param>
    /// <returns>Always true: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("AccountId = ").Append(SecretMask.Text);
        builder.Append(", Token = ").Append(SecretMask.Text);
        builder.Append(", Environment = ").Append(Environment);
        return true;
    }
}
