using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>
/// The rules about which DNS records the plugin writes and when two are the same.
/// </summary>
public sealed class CloudflareDnsRecordsTests
{
    /// <summary>Builds a record without an id.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The record name.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record.</returns>
    private static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int ttl = 3600,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, ttl, priority);
    }

    /// <summary>Every type but the service record and the certificate authority record is supported.</summary>
    [Fact]
    public void IsSupported_ServiceAndAuthorityRecords_AreTheOnlyTypesWithoutSupport()
    {
        RegistrarDnsRecordType[] unsupported = [RegistrarDnsRecordType.Srv, RegistrarDnsRecordType.Caa];

        foreach (var type in Enum.GetValues<RegistrarDnsRecordType>())
        {
            Assert.Equal(!unsupported.Contains(type), CloudflareDnsRecords.IsSupported(type));
        }
    }

    /// <summary>A record with a supported type, a safe name, a value and a sensible TTL is acceptable.</summary>
    [Fact]
    public void IsAcceptable_ValidRecords_AreAccepted()
    {
        Assert.True(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "192.0.2.1")));
        var mail = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 10);
        Assert.True(CloudflareDnsRecords.IsAcceptable(mail));
        Assert.True(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Txt, "_dmarc", "v=DMARC1", 0)));
    }

    /// <summary>
    /// A service record, a name that could change the path, an empty value and a mail exchanger without a priority are
    /// refused before anything is sent.
    /// </summary>
    [Fact]
    public void IsAcceptable_InvalidRecords_AreRefused()
    {
        var service = Record(RegistrarDnsRecordType.Srv, "_sip._tcp", "sip.example.net", 3600, 1);
        Assert.False(CloudflareDnsRecords.IsAcceptable(service));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "..", "192.0.2.1")));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "a/b", "192.0.2.1")));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "  ")));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "192.0.2.1", -1)));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.A, "@", "192.0.2.1", 30)));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net")));
        var tooHigh = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 70000);
        Assert.False(CloudflareDnsRecords.IsAcceptable(tooHigh));
    }

    /// <summary>A text record is compared exactly; other values ignore case and a trailing dot.</summary>
    [Fact]
    public void Same_TextIsExactAndOtherValuesAreNot()
    {
        Assert.False(CloudflareDnsRecords.Same(
            Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all"),
            Record(RegistrarDnsRecordType.Txt, "@", "V=SPF1 -ALL")));
        Assert.True(CloudflareDnsRecords.Same(
            Record(RegistrarDnsRecordType.Cname, "WWW", "Target.Example.net."),
            Record(RegistrarDnsRecordType.Cname, "www", "target.example.net")));
    }

    /// <summary>
    /// Records of another type, name or value are not the same, and a mail exchanger also needs its priority.
    /// </summary>
    [Fact]
    public void Same_DifferentTypeNameValueOrPriority_IsNotTheSame()
    {
        var record = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");

        Assert.False(CloudflareDnsRecords.Same(record, record with { Type = RegistrarDnsRecordType.Aaaa }));
        Assert.False(CloudflareDnsRecords.Same(record, record with { Host = "api" }));
        Assert.False(CloudflareDnsRecords.Same(record, record with { Value = "192.0.2.2" }));
        var mail = Record(RegistrarDnsRecordType.Mx, "@", "mail.example.net", 3600, 10);
        Assert.False(CloudflareDnsRecords.Same(mail, mail with { Priority = 20 }));
        Assert.True(CloudflareDnsRecords.Same(mail, mail with { Ttl = 600 }));
    }

    /// <summary>A record held satisfies the wanted content when the TTL agrees or none was asked for.</summary>
    [Fact]
    public void Satisfies_TtlOfZeroMeansAnyTtl()
    {
        var held = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 600);

        Assert.True(CloudflareDnsRecords.Satisfies(held, held with { Ttl = 0 }));
        Assert.True(CloudflareDnsRecords.Satisfies(held, held with { Ttl = 600 }));
        Assert.False(CloudflareDnsRecords.Satisfies(held, held with { Ttl = 3600 }));
    }

    /// <summary>A record can be looked for with a supported type, a safe name and a value, whatever its TTL.</summary>
    [Fact]
    public void IsFindable_IgnoresTheTimeToLive()
    {
        Assert.True(CloudflareDnsRecords.IsFindable(Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 30)));
        Assert.False(CloudflareDnsRecords.IsFindable(Record(RegistrarDnsRecordType.Srv, "www", "x")));
        Assert.False(CloudflareDnsRecords.IsFindable(Record(RegistrarDnsRecordType.A, "a/b", "192.0.2.1")));
        Assert.False(CloudflareDnsRecords.IsFindable(Record(RegistrarDnsRecordType.A, "www", " ")));
    }

    /// <summary>The time to live is zero (automatic) or within the documented range of 60 to 86400 seconds.</summary>
    /// <param name="ttl">The time to live.</param>
    /// <param name="expected">Whether the record is acceptable with it.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(86400, true)]
    [InlineData(86401, false)]
    public void IsAcceptable_TimeToLive_IsAutomaticOrWithinTheRange(int ttl, bool expected)
    {
        var record = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", ttl);

        Assert.Equal(expected, CloudflareDnsRecords.IsAcceptable(record));
    }

    /// <summary>Only the records that resolve a name to an address can be proxied.</summary>
    [Fact]
    public void IsProxyable_Types_AreAddressAndAliasRecords()
    {
        foreach (var type in Enum.GetValues<RegistrarDnsRecordType>())
        {
            var expected = type is RegistrarDnsRecordType.A or RegistrarDnsRecordType.Aaaa
                or RegistrarDnsRecordType.Cname;
            Assert.Equal(expected, CloudflareDnsRecords.IsProxyable(type));
        }
    }

    /// <summary>A proxied record must be of a proxyable type and have the automatic time to live.</summary>
    [Fact]
    public void IsAcceptable_ProxiedRecord_NeedsAProxyableTypeAndTheAutomaticTtl()
    {
        var address = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0) with { Proxied = true };

        Assert.True(CloudflareDnsRecords.IsAcceptable(address));
        Assert.False(CloudflareDnsRecords.IsAcceptable(address with { Ttl = 300 }));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Txt, "www", "x", 0) with
        {
            Proxied = true,
        }));
        Assert.True(CloudflareDnsRecords.IsAcceptable(address with { Proxied = false, Ttl = 300 }));
        Assert.True(CloudflareDnsRecords.IsAcceptable(
            Record(RegistrarDnsRecordType.Txt, "www", "x", 300) with { Proxied = false }));
    }

    /// <summary>A CAA record is supported and must hold flags, a tag and a value.</summary>
    [Fact]
    public void IsAcceptable_CaaRecord_NeedsReadableFlagsTagAndValue()
    {
        Assert.True(CloudflareDnsRecords.IsAcceptable(
            Record(RegistrarDnsRecordType.Caa, "@", "0 issue \"ca.example\"")));
        Assert.False(CloudflareDnsRecords.IsAcceptable(Record(RegistrarDnsRecordType.Caa, "@", "ca.example")));
        Assert.False(CloudflareDnsRecords.IsFindable(Record(RegistrarDnsRecordType.Caa, "@", "ca.example")));
    }

    /// <summary>
    /// Two CAA records are the same when flags, tag and value agree, whatever the writing of the text.
    /// </summary>
    [Fact]
    public void Same_CaaRecords_CompareTheirContent()
    {
        var first = Record(RegistrarDnsRecordType.Caa, "@", "0 issue \"ca.example\"");

        Assert.True(CloudflareDnsRecords.Same(first, Record(RegistrarDnsRecordType.Caa, "@", "0  ISSUE ca.example")));
        var other = Record(RegistrarDnsRecordType.Caa, "@", "0 issue \"other.example\"");
        Assert.False(CloudflareDnsRecords.Same(first, other));
        var flagged = Record(RegistrarDnsRecordType.Caa, "@", "128 issue \"ca.example\"");
        Assert.False(CloudflareDnsRecords.Same(first, flagged));
        Assert.False(CloudflareDnsRecords.Same(first, Record(RegistrarDnsRecordType.Caa, "@", "not a record")));
    }

    /// <summary>A record is satisfied only on the proxy flag and the comment the host stated.</summary>
    [Fact]
    public void Satisfies_ProxyFlagAndComment_AreComparedOnlyWhenStated()
    {
        var held = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0) with { Proxied = true, Comment = "edge" };
        var wanted = Record(RegistrarDnsRecordType.A, "www", "192.0.2.1", 0);

        Assert.True(CloudflareDnsRecords.Satisfies(held, wanted));
        Assert.True(CloudflareDnsRecords.Satisfies(held, wanted with { Proxied = true, Comment = "edge" }));
        Assert.False(CloudflareDnsRecords.Satisfies(held, wanted with { Proxied = false }));
        Assert.False(CloudflareDnsRecords.Satisfies(held, wanted with { Comment = "other" }));
        Assert.False(CloudflareDnsRecords.Satisfies(held, wanted with { Comment = string.Empty }));
    }

    /// <summary>
    /// A comment Cloudflare holds as none agrees with an empty one, and the flag of a type that has none is ignored.
    /// </summary>
    [Fact]
    public void Satisfies_NoCommentAndAnUnproxyableType_AgreeWithWhatIsStated()
    {
        var held = Record(RegistrarDnsRecordType.Txt, "note", "hello", 0);

        Assert.True(CloudflareDnsRecords.Satisfies(held, held with { Comment = string.Empty }));
        Assert.True(CloudflareDnsRecords.Satisfies(held, held with { Proxied = false }));
    }
}
