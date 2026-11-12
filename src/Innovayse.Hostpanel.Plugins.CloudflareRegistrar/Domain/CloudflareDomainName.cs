namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>A domain name the plugin has checked.</summary>
/// <param name="Name">The name in lower case without a trailing dot, such as <c>example.co.uk</c>.</param>
internal sealed record CloudflareDomainName(string Name)
{
    /// <summary>Checks a name the host sent.</summary>
    /// <param name="text">The text, possibly null.</param>
    /// <returns>The checked name, or null when the text is not a domain name of ASCII labels.</returns>
    public static CloudflareDomainName? TryParse(string? text)
    {
        var name = CloudflareHostName.Normalize(text);
        return name is null ? null : new CloudflareDomainName(name);
    }
}
