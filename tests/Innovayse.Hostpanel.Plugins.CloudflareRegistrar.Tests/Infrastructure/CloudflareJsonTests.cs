using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>The one JSON setup: strict about what it reads, and plain about what it writes.</summary>
public sealed class CloudflareJsonTests
{
    /// <summary>A body is written with the snake case names the wire records give their members.</summary>
    [Fact]
    public void Write_Record_UsesTheNamesOfTheWireMembers()
    {
        var json = CloudflareJson.Write(new CloudflareAutoRenewWire(true));

        Assert.Equal("{\"auto_renew\":true}", json);
    }

    /// <summary>A member that is null and may be left out is not written; one that must be there is.</summary>
    [Fact]
    public void Write_NullOptionalMember_IsLeftOut()
    {
        var mail = new CloudflareRecordBodyWire("MX", "example.com", "mail.example.net", 1, 10);
        var address = new CloudflareRecordBodyWire("A", "example.com", "192.0.2.1", 1, null);

        var withPriority = CloudflareJson.Write(mail);
        var without = CloudflareJson.Write(address);

        Assert.Equal(
            "{\"type\":\"MX\",\"name\":\"example.com\",\"content\":\"mail.example.net\",\"ttl\":1,\"priority\":10}",
            withPriority);
        Assert.Equal("{\"type\":\"A\",\"name\":\"example.com\",\"content\":\"192.0.2.1\",\"ttl\":1}", without);
    }

    /// <summary>An answer is read by the exact names of the wire members, and unknown members are ignored.</summary>
    [Fact]
    public void TryRead_ExactNames_ReadsAndIgnoresTheRest()
    {
        var zone = CloudflareJson.TryRead<CloudflareZoneWire>("{\"id\":\"z1\",\"name\":\"example.com\",\"plan\":{}}");

        Assert.Equal(new CloudflareZoneWire("z1", "example.com"), zone);
    }

    /// <summary>A name in another case is not the same member, so nothing is read from it.</summary>
    [Fact]
    public void TryRead_NameInAnotherCase_IsNotRead()
    {
        var zone = CloudflareJson.TryRead<CloudflareZoneWire>("{\"ID\":\"z1\",\"Name\":\"example.com\"}");

        Assert.NotNull(zone);
        Assert.Null(zone.Id);
        Assert.Null(zone.Name);
    }

    /// <summary>A number must be a JSON number: a string that looks like one is not read as one.</summary>
    [Fact]
    public void TryRead_NumberAsString_IsNotAShape()
    {
        Assert.Null(CloudflareJson.TryRead<CloudflareRecordWire>("{\"ttl\":\"300\"}"));
        Assert.Equal(300, CloudflareJson.TryRead<CloudflareRecordWire>("{\"ttl\":300}")?.Ttl);
    }

    /// <summary>A body that is not JSON, or is the JSON null, reads as nothing.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"id\":")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    public void TryRead_NotJsonOfTheShape_ReadsAsNothing(string body)
    {
        Assert.Null(CloudflareJson.TryRead<CloudflareZoneWire>(body));
    }

    /// <summary>An answer that must have the documented shape throws as unexpected when it has not.</summary>
    [Fact]
    public void Read_NotTheDocumentedShape_ThrowsUnexpectedWithoutTheBody()
    {
        var thrown = Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareJson.Read<CloudflareZoneWire>(CloudflareOperations.GetZone, "BODY-MARKER-4711"));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
        Assert.Contains(CloudflareOperations.GetZone, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("BODY-MARKER-4711", thrown.Message, StringComparison.Ordinal);
    }
}
