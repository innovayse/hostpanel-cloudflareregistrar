using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>A page of registrations is read with the rules of one registration, and carries the next cursor.</summary>
public sealed class CloudflareRegistrationPageReaderTests
{
    /// <summary>Builds a registration as Cloudflare writes it.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The wire registration.</returns>
    private static CloudflareRegistrationWire Registration(string? name)
    {
        return new CloudflareRegistrationWire(
            name,
            "active",
            new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
            true,
            "redaction",
            true);
    }

    /// <summary>Builds a page.</summary>
    /// <param name="cursor">The cursor of the next page, or null.</param>
    /// <param name="elements">The elements.</param>
    /// <returns>The wire page.</returns>
    private static CloudflarePageWire<CloudflareRegistrationWire> Page(
        string? cursor,
        params CloudflareRegistrationWire?[] elements)
    {
        return new CloudflarePageWire<CloudflareRegistrationWire>(
            elements,
            new CloudflareResultInfoWire(null, null, cursor),
            true);
    }

    /// <summary>Every registration is read, with its name in lower case, and the cursor is kept.</summary>
    [Fact]
    public void Read_Page_HoldsTheRegistrationsAndTheCursor()
    {
        var page = CloudflareRegistrationPageReader.Read(
            "Test",
            Page("next-2", Registration("One.Example.Test"), Registration("two.example.test")));

        Assert.Equal(
            new[] { "one.example.test", "two.example.test" },
            page.Registrations.Select(registration => registration.Name.Name));
        Assert.Equal("next-2", page.NextCursor);
    }

    /// <summary>An empty cursor, a missing cursor and a missing result info all end the list.</summary>
    [Fact]
    public void Read_NoCursor_IsTheLastPage()
    {
        Assert.Null(CloudflareRegistrationPageReader.Read("Test", Page(string.Empty)).NextCursor);
        Assert.Null(CloudflareRegistrationPageReader.Read("Test", Page(null)).NextCursor);

        var withoutInfo = new CloudflarePageWire<CloudflareRegistrationWire>([], null, true);
        Assert.Null(CloudflareRegistrationPageReader.Read("Test", withoutInfo).NextCursor);
    }

    /// <summary>A page without a result, an empty element or a registration without a usable name throws.</summary>
    [Fact]
    public void Read_NotAPage_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(() => CloudflareRegistrationPageReader.Read(
            "Test",
            new CloudflarePageWire<CloudflareRegistrationWire>(null, null, true)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRegistrationPageReader.Read("Test", Page(null, (CloudflareRegistrationWire?)null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRegistrationPageReader.Read("Test", Page(null, Registration(null))));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareRegistrationPageReader.Read("Test", Page(null, Registration("a/b"))));
    }
}
