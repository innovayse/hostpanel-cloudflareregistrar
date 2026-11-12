namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>The WHOIS privacy mode of a registration, one value for each documented word.</summary>
internal enum CloudflarePrivacyMode
{
    /// <summary>WHOIS privacy is off (<c>off</c>).</summary>
    Off = 1,

    /// <summary>The WHOIS record is redacted (<c>redaction</c>).</summary>
    Redaction = 2,
}
