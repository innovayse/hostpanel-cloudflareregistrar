namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>A DNS record the fake Cloudflare holds in a zone.</summary>
/// <param name="Id">The identifier Cloudflare gave the record.</param>
/// <param name="Type">The type word, as Cloudflare writes it.</param>
/// <param name="Name">The complete name of the record.</param>
/// <param name="Content">
/// The value, as Cloudflare writes it (a text value is quoted, and a CAA value is the flags, the tag and the quoted
/// value).
/// </param>
/// <param name="Ttl">The time to live in seconds, where 1 stands for automatic.</param>
/// <param name="Priority">The priority, or null.</param>
/// <param name="Proxied">Whether Cloudflare proxies the record.</param>
/// <param name="Comment">The note kept with the record, or null for none.</param>
internal sealed record FakeRecord(
    string Id,
    string Type,
    string Name,
    string Content,
    int Ttl,
    int? Priority = null,
    bool Proxied = false,
    string? Comment = null);
