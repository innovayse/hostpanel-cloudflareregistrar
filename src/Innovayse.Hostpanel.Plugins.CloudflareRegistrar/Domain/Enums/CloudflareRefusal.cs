namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>
/// Why a call was not carried out. A refusal Cloudflare gives is decided from the HTTP status alone: the Registrar API
/// documents no error code for it, so no code and no message is read.
/// </summary>
internal enum CloudflareRefusal
{
    /// <summary>The account holds no such domain, or the domain has no zone.</summary>
    NotFound = 1,

    /// <summary>The token is unknown, expired or not allowed to do this (401 or 403).</summary>
    AccessDenied = 2,

    /// <summary>The Registrar sandbox has no such call, so nothing was sent.</summary>
    NoSandbox = 3,
}
