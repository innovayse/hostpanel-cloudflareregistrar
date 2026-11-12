namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>Why a domain check says a name cannot be registered, one value for each documented reason.</summary>
internal enum CloudflareUnavailableReason
{
    /// <summary>The name is taken (<c>domain_unavailable</c>).</summary>
    DomainUnavailable = 1,

    /// <summary>The name is premium priced, which the API does not register (<c>domain_premium</c>).</summary>
    DomainPremium = 2,

    /// <summary>The dashboard sells the extension, the API does not (<c>extension_not_supported_via_api</c>).</summary>
    ExtensionNotSupportedViaApi = 3,

    /// <summary>Cloudflare Registrar does not sell the extension (<c>extension_not_supported</c>).</summary>
    ExtensionNotSupported = 4,

    /// <summary>The registry froze new registrations (<c>extension_disallows_registration</c>).</summary>
    ExtensionDisallowsRegistration = 5,
}
