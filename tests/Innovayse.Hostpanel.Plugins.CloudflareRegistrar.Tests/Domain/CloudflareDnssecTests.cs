using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>What Cloudflare holds for the DNSSEC of a zone, and when a wanted list is the one it publishes.</summary>
public sealed class CloudflareDnssecTests
{
    /// <summary>The record Cloudflare publishes in the tests.</summary>
    private static readonly RegistrarDsRecord Published = new(2371, 13, 2, "48E939042E82C22542CB377B580DFDC5");

    /// <summary>Builds an active DNSSEC that publishes the record of the tests.</summary>
    /// <returns>The DNSSEC.</returns>
    private static CloudflareDnssec Active()
    {
        return new CloudflareDnssec(CloudflareDnssecStatus.Active, [Published]);
    }

    /// <summary>DNSSEC is off when it is disabled or being switched off, and in no other status.</summary>
    /// <param name="status">The number of the status.</param>
    /// <param name="expected">Whether it is off.</param>
    [Theory]
    [InlineData((int)CloudflareDnssecStatus.Active, false)]
    [InlineData((int)CloudflareDnssecStatus.Pending, false)]
    [InlineData((int)CloudflareDnssecStatus.Error, false)]
    [InlineData((int)CloudflareDnssecStatus.Disabled, true)]
    [InlineData((int)CloudflareDnssecStatus.PendingDisabled, true)]
    public void IsOff_Status_IsOnlyTrueForDisabledAndPendingDisabled(int status, bool expected)
    {
        Assert.Equal(expected, new CloudflareDnssec((CloudflareDnssecStatus)status, []).IsOff);
    }

    /// <summary>The published record is published, whatever the case of the digest.</summary>
    [Fact]
    public void Publishes_SameRecord_IsTrueIgnoringTheCaseOfTheDigest()
    {
        var wanted = new RegistrarDsRecord(2371, 13, 2, "48e939042e82c22542cb377b580dfdc5");

        Assert.True(Active().Publishes([wanted]));
    }

    /// <summary>
    /// A record that differs in any member, no record and an extra record are not the published list.
    /// </summary>
    [Fact]
    public void Publishes_OtherList_IsFalse()
    {
        Assert.False(Active().Publishes([Published with { KeyTag = 1 }]));
        Assert.False(Active().Publishes([Published with { Algorithm = 8 }]));
        Assert.False(Active().Publishes([Published with { DigestType = 1 }]));
        Assert.False(Active().Publishes([Published with { Digest = "AB" }]));
        Assert.False(Active().Publishes([]));
        Assert.False(Active().Publishes([Published, Published with { KeyTag = 1 }]));
    }

    /// <summary>A DNSSEC that publishes nothing publishes no list but the empty one.</summary>
    [Fact]
    public void Publishes_NothingPublished_IsOnlyTheEmptyList()
    {
        var off = new CloudflareDnssec(CloudflareDnssecStatus.Disabled, []);

        Assert.True(off.Publishes([]));
        Assert.False(off.Publishes([Published]));
    }
}
