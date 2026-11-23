using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// A DNS record is turned into the wire shape and back in one place: the type words, the complete name, the automatic
/// time to live and the quoting of a text.
/// </summary>
public sealed class CloudflareRecordMapperTests
{
    /// <summary>The zone every test reads and writes.</summary>
    private static readonly CloudflareZone Zone = new("zone0001", new CloudflareDomainName("example.com"));

    /// <summary>Builds a record as Cloudflare returns it.</summary>
    /// <param name="type">The type word.</param>
    /// <param name="name">The complete name.</param>
    /// <param name="content">The content.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <param name="id">The identifier.</param>
    /// <returns>The wire record.</returns>
    private static CloudflareRecordWire Wire(
        string? type,
        string? name = "www.example.com",
        string? content = "192.0.2.1",
        int? ttl = 300,
        int? priority = null,
        string? id = "rec0001")
    {
        return new CloudflareRecordWire(id, type, name, content, ttl, priority);
    }

    /// <summary>Every type word the plugin supports reads as its type and writes back as the same word.</summary>
    /// <param name="word">The word.</param>
    /// <param name="type">The type.</param>
    [Theory]
    [InlineData("A", RegistrarDnsRecordType.A)]
    [InlineData("AAAA", RegistrarDnsRecordType.Aaaa)]
    [InlineData("CNAME", RegistrarDnsRecordType.Cname)]
    [InlineData("MX", RegistrarDnsRecordType.Mx)]
    [InlineData("TXT", RegistrarDnsRecordType.Txt)]
    [InlineData("NS", RegistrarDnsRecordType.Ns)]
    public void TypeWords_RoundTrip(string word, RegistrarDnsRecordType type)
    {
        var content = type == RegistrarDnsRecordType.Txt ? "\"text\"" : "value.example.net";
        var priority = type == RegistrarDnsRecordType.Mx ? 10 : (int?)null;

        var record = CloudflareRecordMapper.FromWire("Test", Zone, Wire(word, content: content, priority: priority));

        Assert.Equal(type, record?.Type);
        Assert.Equal(word, CloudflareRecordMapper.WordOf(type));
    }

    /// <summary>The service record has no word, because the plugin cannot write it.</summary>
    [Fact]
    public void WordOf_ServiceRecord_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CloudflareRecordMapper.WordOf(RegistrarDnsRecordType.Srv));
    }

    /// <summary>A record is read with its identifier, its name relative to the zone and its value.</summary>
    [Fact]
    public void FromWire_Record_IsReadRelativeToTheZone()
    {
        var record = CloudflareRecordMapper.FromWire("Test", Zone, Wire("A"));

        var expected = new RegistrarDnsRecord("rec0001", RegistrarDnsRecordType.A, "www", "192.0.2.1", 300, null);
        Assert.Equal(expected, record);
    }

    /// <summary>The apex of the zone is the apex sign, and the automatic time to live is zero.</summary>
    [Fact]
    public void FromWire_ApexWithAutomaticTtl_IsTheApexSignAndZero()
    {
        var record = CloudflareRecordMapper.FromWire("Test", Zone, Wire("A", name: "example.com", ttl: 1));

        Assert.Equal("@", record?.Host);
        Assert.Equal(0, record?.Ttl);
    }

    /// <summary>A mail exchanger keeps its priority; any other type has none even when Cloudflare sends one.</summary>
    [Fact]
    public void FromWire_Priority_IsKeptOnlyForAMailExchanger()
    {
        var mail = CloudflareRecordMapper.FromWire("Test", Zone, Wire("MX", content: "mail.example.net", priority: 10));
        var address = CloudflareRecordMapper.FromWire("Test", Zone, Wire("A", priority: 5));

        Assert.Equal(10, mail?.Priority);
        Assert.Null(address?.Priority);
    }

    /// <summary>The text of a TXT record is read without its quotes.</summary>
    [Fact]
    public void FromWire_TextRecord_IsUnquoted()
    {
        var record = CloudflareRecordMapper.FromWire("Test", Zone, Wire("TXT", content: "\"v=spf1 -all\""));

        Assert.Equal("v=spf1 -all", record?.Value);
    }

    /// <summary>A record of a type the plugin does not represent is left out, not an error.</summary>
    /// <param name="type">The type word.</param>
    [Theory]
    [InlineData("SRV")]
    [InlineData("HTTPS")]
    [InlineData("a")]
    [InlineData(null)]
    public void FromWire_UnsupportedType_IsLeftOut(string? type)
    {
        Assert.Null(CloudflareRecordMapper.FromWire("Test", Zone, Wire(type)));
    }

    /// <summary>
    /// A record of a supported type that lacks something the plugin needs, or has an identifier or a name that
    /// cannot be used, is an answer that is not what the documentation describes.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="name">The complete name.</param>
    /// <param name="content">The content.</param>
    /// <param name="ttl">The time to live.</param>
    [Theory]
    [InlineData(null, "www.example.com", "192.0.2.1", 300)]
    [InlineData("rec/1", "www.example.com", "192.0.2.1", 300)]
    [InlineData("rec0001", null, "192.0.2.1", 300)]
    [InlineData("rec0001", "www.example.org", "192.0.2.1", 300)]
    [InlineData("rec0001", "www.example.com", null, 300)]
    [InlineData("rec0001", "www.example.com", "192.0.2.1", null)]
    public void FromWire_UnusableRecord_Throws(string? id, string? name, string? content, int? ttl)
    {
        var wire = Wire("A", name, content, ttl, id: id);

        var thrown = Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRecordMapper.FromWire("Test", Zone, wire));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>A mail exchanger without a priority, and a text that is not quoted, are not understood.</summary>
    [Fact]
    public void FromWire_MailWithoutPriorityOrTextWithoutQuotes_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRecordMapper.FromWire("Test", Zone, Wire("MX", content: "mail.example.net")));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRecordMapper.FromWire("Test", Zone, Wire("TXT", content: "v=spf1 -all")));
    }

    /// <summary>A record is written with its complete name, type word, content, time to live and priority.</summary>
    [Fact]
    public void ToBody_Record_CarriesTheCompleteNameAndNothingElse()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "mail", " mx.example.net ", 600, 20);

        var body = CloudflareRecordMapper.ToBody(Zone, record);

        Assert.Equal(new CloudflareRecordBodyWire("MX", "mail.example.com", "mx.example.net", 600, 20), body);
    }

    /// <summary>The apex sign becomes the zone name, a time to live of zero becomes the automatic one.</summary>
    [Fact]
    public void ToBody_ApexWithTtlZero_IsTheZoneNameWithAutomaticTtl()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "@", "192.0.2.1", 0, 5);

        var body = CloudflareRecordMapper.ToBody(Zone, record);

        Assert.Equal(new CloudflareRecordBodyWire("A", "example.com", "192.0.2.1", 1, null), body);
    }

    /// <summary>The text of a TXT record is written as one quoted string.</summary>
    [Fact]
    public void ToBody_TextRecord_IsQuoted()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "v=spf1 \"x\" -all", 300, null);

        var body = CloudflareRecordMapper.ToBody(Zone, record);

        Assert.Equal("\"v=spf1 \\\"x\\\" -all\"", body.Content);
    }

    /// <summary>The proxy flag and the comment of a record Cloudflare returned are kept.</summary>
    [Fact]
    public void FromWire_ProxyFlagAndComment_AreKept()
    {
        var wire = Wire("A") with { Proxied = true, Comment = "edge" };

        var record = CloudflareRecordMapper.FromWire("Test", Zone, wire);

        Assert.True(record?.Proxied);
        Assert.Equal("edge", record?.Comment);
    }

    /// <summary>The proxy flag is written for a type that can be proxied and left out for any other.</summary>
    [Fact]
    public void ToBody_ProxyFlag_IsWrittenOnlyForAProxyableType()
    {
        var address = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null)
        {
            Proxied = true,
        };
        var text = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "www", "hello", 300, null)
        {
            Proxied = false,
        };

        Assert.True(CloudflareRecordMapper.ToBody(Zone, address).Proxied);
        Assert.Null(CloudflareRecordMapper.ToBody(Zone, text).Proxied);
    }

    /// <summary>
    /// A flag and a comment the host did not state are left out of the body, so they are never touched.
    /// </summary>
    [Fact]
    public void ToBody_NothingStated_LeavesTheFlagAndTheCommentOut()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 300, null);

        var json = CloudflareJson.Write(CloudflareRecordMapper.ToBody(Zone, record));

        Assert.DoesNotContain("proxied", json, StringComparison.Ordinal);
        Assert.DoesNotContain("comment", json, StringComparison.Ordinal);
        Assert.DoesNotContain("data", json, StringComparison.Ordinal);
    }

    /// <summary>The comment the host states is written.</summary>
    [Fact]
    public void ToBody_Comment_IsWritten()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 300, null)
        {
            Comment = "edge",
        };

        Assert.Equal("edge", CloudflareRecordMapper.ToBody(Zone, record).Comment);
    }

    /// <summary>A CAA record is written as its data and without a content, and read back from its data.</summary>
    [Fact]
    public void CaaRecord_IsWrittenAsDataAndReadBackAsText()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Caa, "@", "0 issue \"ca.example\"", 0, null);

        var body = CloudflareRecordMapper.ToBody(Zone, record);

        Assert.Equal("CAA", body.Type);
        Assert.Null(body.Content);
        Assert.Equal(new CloudflareCaaDataWire(0, "issue", "ca.example"), body.Data);
        Assert.DoesNotContain("\"content\"", CloudflareJson.Write(body), StringComparison.Ordinal);

        var wire = new CloudflareRecordWire(
            "rec0001",
            "CAA",
            "example.com",
            "0 issue \"ignored\"",
            1,
            null,
            false,
            null,
            new CloudflareCaaDataWire(0, "ISSUE", "ca.example"));
        var read = CloudflareRecordMapper.FromWire("Test", Zone, wire);
        Assert.Equal("0 issue \"ca.example\"", read?.Value);
        Assert.Equal("@", read?.Host);
    }

    /// <summary>
    /// A CAA record that Cloudflare returns without its data or with data that is no CAA record, or a value the plugin
    /// cannot write, is refused.
    /// </summary>
    [Fact]
    public void CaaRecord_WithoutDataOrWithAnUnreadableValue_Throws()
    {
        var noData = new CloudflareRecordWire("rec0001", "CAA", "example.com", "0 issue x", 1, null);
        var noTag = noData with { Data = new CloudflareCaaDataWire(0, null, "ca.example") };
        var badFlags = noData with { Data = new CloudflareCaaDataWire(256, "issue", "ca.example") };
        var badTag = noData with { Data = new CloudflareCaaDataWire(0, "is sue", "ca.example") };
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Caa, "@", "not a record", 0, null);

        Assert.Throws<CloudflareUnavailableException>(() => CloudflareRecordMapper.FromWire("Test", Zone, noData));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareRecordMapper.FromWire("Test", Zone, noTag));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareRecordMapper.FromWire("Test", Zone, badFlags));
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareRecordMapper.FromWire("Test", Zone, badTag));
        Assert.Throws<InvalidOperationException>(() => CloudflareRecordMapper.ToBody(Zone, record));
    }
}
