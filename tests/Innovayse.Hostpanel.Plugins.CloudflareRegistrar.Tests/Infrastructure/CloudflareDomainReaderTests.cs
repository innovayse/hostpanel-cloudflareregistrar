using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>A registration is read strictly: every required member, every word from the documented list.</summary>
public sealed class CloudflareDomainReaderTests
{
    /// <summary>The domain every test asks about.</summary>
    private static readonly CloudflareDomainName Domain = new("example.com");

    /// <summary>The expiry of the registration the tests build.</summary>
    private static readonly DateTimeOffset Expiry = new(2027, 3, 4, 5, 6, 7, TimeSpan.Zero);

    /// <summary>Builds a registration as Cloudflare writes it, complete unless the test changes a member.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="status">The status word.</param>
    /// <param name="expires">The expiry, or null.</param>
    /// <param name="autoRenew">The automatic renewal flag, or null.</param>
    /// <param name="privacy">The privacy mode word.</param>
    /// <param name="locked">The lock flag, or null.</param>
    /// <returns>The wire record.</returns>
    private static CloudflareRegistrationWire Wire(
        string? name = "example.com",
        string? status = "active",
        DateTimeOffset? expires = null,
        bool? autoRenew = true,
        string? privacy = "redaction",
        bool? locked = false)
    {
        return new CloudflareRegistrationWire(name, status, expires ?? Expiry, autoRenew, privacy, locked);
    }

    /// <summary>A complete registration is understood, with redaction read as privacy on.</summary>
    [Fact]
    public void Read_CompleteRegistration_IsUnderstood()
    {
        var info = CloudflareDomainReader.Read("Test", Domain, Wire());

        Assert.Equal(CloudflareDomainStatus.Active, info.Status);
        Assert.Equal(Expiry, info.ExpiresAt);
        Assert.True(info.AutoRenew);
        Assert.True(info.Privacy);
        Assert.False(info.Locked);
    }

    /// <summary>Privacy mode off is privacy off.</summary>
    [Fact]
    public void Read_PrivacyModeOff_IsPrivacyOff()
    {
        Assert.False(CloudflareDomainReader.Read("Test", Domain, Wire(privacy: "off")).Privacy);
    }

    /// <summary>A pending registration and a pending transfer may have no expiry yet.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("registration_pending")]
    [InlineData("transfer_pending")]
    public void Read_PendingWithoutExpiry_IsAllowed(string status)
    {
        var wire = Wire(status: status) with { ExpiresAt = null };

        Assert.Null(CloudflareDomainReader.Read("Test", Domain, wire).ExpiresAt);
    }

    /// <summary>Any other status without an expiry is not what the documentation describes.</summary>
    [Fact]
    public void Read_ActiveWithoutExpiry_Throws()
    {
        var wire = Wire() with { ExpiresAt = null };

        var thrown = Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareDomainReader.Read("Test", Domain, wire));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>
    /// A registration for another domain, with an unknown word or without a required flag is refused, and nothing is
    /// guessed.
    /// </summary>
    [Fact]
    public void Read_WrongOrIncompleteRegistration_Throws()
    {
        var wrong = new[]
        {
            Wire(name: "other.com"),
            Wire(name: null),
            Wire(status: "gone"),
            Wire(status: null),
            Wire(privacy: "full"),
            Wire(autoRenew: null),
            Wire(locked: null),
        };

        Assert.All(
            wrong,
            wire => Assert.Throws<CloudflareUnavailableException>(
                () => CloudflareDomainReader.Read("Test", Domain, wire)));
    }
}
