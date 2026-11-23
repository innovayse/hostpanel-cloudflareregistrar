namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>The DNSSEC the fake Cloudflare holds for a zone.</summary>
internal sealed class FakeDnssec
{
    /// <summary>The key tag of the signing key the fake publishes.</summary>
    public const int KeyTag = 2371;

    /// <summary>The algorithm number the fake publishes, which Cloudflare writes as a text.</summary>
    public const string Algorithm = "13";

    /// <summary>The digest type number the fake publishes, which Cloudflare writes as a text.</summary>
    public const string DigestType = "2";

    /// <summary>The digest the fake publishes.</summary>
    public const string Digest = "48E939042E82C22542CB377B580DFDC52A361CEFDC72E7F9107E2B6BD9306A45";

    /// <summary>Gets or sets the status word, as Cloudflare writes it.</summary>
    public string Status { get; set; } = "disabled";

    /// <summary>Gets or sets the status word a switch off ends in.</summary>
    public string StatusAfterDisable { get; set; } = "disabled";
}
