namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>A domain name the plugin has checked.</summary>
/// <param name="Name">The name in lower case without a trailing dot, such as <c>example.co.uk</c>.</param>
internal sealed record CloudflareDomainName(string Name)
{
    /// <summary>The end of every name below the extension of the United Kingdom, whose registry has no code.</summary>
    private const string UkSuffix = ".uk";

    /// <summary>The character that separates the labels of a name.</summary>
    private const char Dot = '.';

    /// <summary>
    /// Gets the extension of a registrable name: everything after its first label, such as <c>com</c> for
    /// <c>example.com</c> and <c>co.uk</c> for <c>example.co.uk</c>.
    /// </summary>
    public string Extension => Name[(Name.IndexOf(Dot, StringComparison.Ordinal) + 1)..];

    /// <summary>
    /// Gets a value that says whether a transfer of this name needs the authorization code of the losing registrar:
    /// every extension but the ones below <c>uk</c>, which have none.
    /// </summary>
    public bool TakesAuthCode => !Name.EndsWith(UkSuffix, StringComparison.Ordinal);

    /// <summary>Checks a name the host sent.</summary>
    /// <param name="text">The text, possibly null.</param>
    /// <returns>The checked name, or null when the text is not a domain name of ASCII labels.</returns>
    public static CloudflareDomainName? TryParse(string? text)
    {
        var name = CloudflareHostName.Normalize(text);
        return name is null ? null : new CloudflareDomainName(name);
    }
}
