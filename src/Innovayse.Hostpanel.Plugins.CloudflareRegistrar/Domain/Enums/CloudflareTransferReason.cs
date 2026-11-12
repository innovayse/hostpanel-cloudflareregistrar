namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>Why a transfer check says a domain cannot be transferred in, one value for each documented one.</summary>
internal enum CloudflareTransferReason
{
    /// <summary>The API excludes the extension (<c>extension_not_supported_via_api</c>).</summary>
    ExtensionNotSupportedViaApi = 1,

    /// <summary>Cloudflare Registrar excludes the extension (<c>extension_not_supported</c>).</summary>
    ExtensionNotSupported = 2,

    /// <summary>The API excludes premium transfers (<c>domain_premium</c>).</summary>
    DomainPremium = 3,

    /// <summary>The extension blocks transfers for now (<c>extension_disallows_transfer</c>).</summary>
    ExtensionDisallowsTransfer = 4,

    /// <summary>No registration record exists for the domain (<c>domain_not_exists</c>).</summary>
    DomainNotExists = 5,

    /// <summary>Cloudflare already serves as the registrar of the domain (<c>domain_on_cloudflare</c>).</summary>
    DomainOnCloudflare = 6,

    /// <summary>The losing registrar reports a transfer prohibited lock (<c>domain_locked</c>).</summary>
    DomainLocked = 7,

    /// <summary>The registry status blocks the transfer (<c>registry_status</c>).</summary>
    RegistryStatus = 8,

    /// <summary>The domain is inside a transfer wait window (<c>domain_outside_transfer_window</c>).</summary>
    DomainOutsideTransferWindow = 9,

    /// <summary>The transfer would exceed the maximum term of the registry (<c>domain_max_term</c>).</summary>
    DomainMaxTerm = 10,

    /// <summary>The authorization code is incorrect (<c>invalid_auth_code</c>).</summary>
    InvalidAuthCode = 11,

    /// <summary>The authorization code fails the base64 validation (<c>invalid_auth_code_format</c>).</summary>
    InvalidAuthCodeFormat = 12,

    /// <summary>DNSSEC is enabled and must be disabled first (<c>dnssec_enabled</c>).</summary>
    DnssecEnabled = 13,

    /// <summary>The account has no zone for the domain (<c>zone_not_found</c>).</summary>
    ZoneNotFound = 14,

    /// <summary>The zone cannot transfer in its current state (<c>zone_status_invalid</c>).</summary>
    ZoneStatusInvalid = 15,

    /// <summary>The plan of the zone fails the transfer requirements (<c>invalid_zone_plan</c>).</summary>
    InvalidZonePlan = 16,

    /// <summary>The endpoint rejects the format of the domain name (<c>domain_unsupported</c>).</summary>
    DomainUnsupported = 17,
}
