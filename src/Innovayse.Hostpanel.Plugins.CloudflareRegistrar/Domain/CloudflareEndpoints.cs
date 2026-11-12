using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The one host the plugin talks to, and the path segment that picks the Registrar environment.</summary>
internal static class CloudflareEndpoints
{
    /// <summary>The host of the API, for production and for the Registrar sandbox alike.</summary>
    public const string Host = "api.cloudflare.com";

    /// <summary>The path every call starts with.</summary>
    public const string ApiPath = "/client/v4/";

    /// <summary>The address every call is built on: the plain https address of the API.</summary>
    public static readonly Uri BaseUri = new(Uri.UriSchemeHttps + Uri.SchemeDelimiter + Host + ApiPath);

    /// <summary>The path segment of the live Registrar.</summary>
    private const string ProductionSegment = "registrar";

    /// <summary>The path segment of the Registrar sandbox.</summary>
    private const string SandboxSegment = "registrar-sandbox";

    /// <summary>Gets the path segment an environment talks to.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>The segment, without slashes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="environment"/> is not a defined value.</exception>
    public static string SegmentOf(CloudflareEnvironment environment)
    {
        return environment switch
        {
            CloudflareEnvironment.Production => ProductionSegment,
            CloudflareEnvironment.Sandbox => SandboxSegment,
            _ => throw new ArgumentOutOfRangeException(
                nameof(environment),
                environment,
                "Not a Registrar environment."),
        };
    }
}
