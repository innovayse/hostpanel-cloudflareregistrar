namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

/// <summary>
/// Why a call was not carried out. A refusal Cloudflare gives is decided from the HTTP status and the numeric error
/// code of the answer, looked up in a fixed table; the message of an error is never read.
/// </summary>
internal enum CloudflareRefusal
{
    /// <summary>The account holds no such domain, or the domain has no zone.</summary>
    NotFound = 1,

    /// <summary>The token is unknown, expired or not allowed to do this (401 or 403).</summary>
    AccessDenied = 2,

    /// <summary>The Registrar sandbox has no such call, so nothing was sent.</summary>
    NoSandbox = 3,

    /// <summary>
    /// The domain check rejected the request: the list holds no valid name or no name of a supported extension
    /// (codes 1006, 1007 and 1008).
    /// </summary>
    DomainRejected = 4,
}
