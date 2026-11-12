namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>A registration the fake Cloudflare holds for the account.</summary>
internal sealed class FakeRegistration
{
    /// <summary>Gets or sets the status word, as Cloudflare writes it.</summary>
    public string Status { get; set; } = "active";

    /// <summary>Gets or sets the moment the registration ends, or null while it is pending.</summary>
    public DateTimeOffset? ExpiresAt { get; set; } = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Gets or sets a value that says whether Cloudflare renews the domain by itself.</summary>
    public bool AutoRenew { get; set; }

    /// <summary>Gets or sets a value that says whether WHOIS redaction is on.</summary>
    public bool Privacy { get; set; } = true;

    /// <summary>Gets or sets a value that says whether the domain is locked for transfer.</summary>
    public bool Locked { get; set; } = true;
}
