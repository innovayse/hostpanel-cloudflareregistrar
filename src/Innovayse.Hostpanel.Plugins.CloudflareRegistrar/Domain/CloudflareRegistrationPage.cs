namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>One page of the registrations of the account.</summary>
/// <param name="Registrations">The registrations of the page.</param>
/// <param name="NextCursor">The cursor Cloudflare gave for the next page, or null on the last page.</param>
internal sealed record CloudflareRegistrationPage(
    IReadOnlyList<CloudflareDomainInfo> Registrations,
    string? NextCursor);
