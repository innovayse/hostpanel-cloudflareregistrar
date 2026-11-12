using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>A domain name is checked before it is put into an address, so no value can add to a path.</summary>
public sealed class CloudflareDomainNameTests
{
    /// <summary>A plain name is lower-cased and loses its trailing dot and its white space.</summary>
    [Fact]
    public void TryParse_PlainName_LowerCasesAndTrims()
    {
        var name = CloudflareDomainName.TryParse("  Example.COM. ");

        Assert.NotNull(name);
        Assert.Equal("example.com", name.Name);
    }

    /// <summary>A name under a second level top level domain is kept whole.</summary>
    [Fact]
    public void TryParse_SecondLevelTld_IsKeptWhole()
    {
        var name = CloudflareDomainName.TryParse("shop.co.uk");

        Assert.NotNull(name);
        Assert.Equal("shop.co.uk", name.Name);
    }

    /// <summary>A punycode label, which is how an international name is written, is accepted.</summary>
    [Fact]
    public void TryParse_PunycodeName_IsAccepted()
    {
        Assert.NotNull(CloudflareDomainName.TryParse("xn--e1afmkfd.com"));
    }

    /// <summary>A name that could change the path, add a query or is not ASCII is refused.</summary>
    /// <param name="text">The text the host sent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("com")]
    [InlineData("a..com")]
    [InlineData(".com")]
    [InlineData("..")]
    [InlineData("-a.com")]
    [InlineData("a-.com")]
    [InlineData("a b.com")]
    [InlineData("a_b.com")]
    [InlineData("a.com/records")]
    [InlineData("a.com?x=1")]
    [InlineData("a.com#x")]
    [InlineData("a%2Ecom")]
    [InlineData("пример.com")]
    public void TryParse_UnsafeOrMalformedName_IsRefused(string? text)
    {
        Assert.Null(CloudflareDomainName.TryParse(text));
    }

    /// <summary>A label of 64 characters is one too long; 63 is the most.</summary>
    [Fact]
    public void TryParse_LabelLength_IsBoundedAtSixtyThree()
    {
        Assert.NotNull(CloudflareDomainName.TryParse(new string('a', 63) + ".com"));
        Assert.Null(CloudflareDomainName.TryParse(new string('a', 64) + ".com"));
    }

    /// <summary>A name over 253 characters is refused even when every label is valid.</summary>
    [Fact]
    public void TryParse_TotalLength_IsBoundedAtTwoHundredFiftyThree()
    {
        var label = new string('a', 60);
        var tooLong = string.Join('.', label, label, label, label, label, "com");

        Assert.Null(CloudflareDomainName.TryParse(tooLong));
    }

    /// <summary>The extension of a name is everything after its first label.</summary>
    /// <param name="name">The name.</param>
    /// <param name="extension">The extension.</param>
    [Theory]
    [InlineData("example.com", "com")]
    [InlineData("example.co.uk", "co.uk")]
    [InlineData("example.uk", "uk")]
    public void Extension_Name_IsEverythingAfterTheFirstLabel(string name, string extension)
    {
        Assert.Equal(extension, new CloudflareDomainName(name).Extension);
    }

    /// <summary>Only the names below uk go without an authorization code.</summary>
    /// <param name="name">The name.</param>
    /// <param name="takes">Whether a transfer of the name needs the code.</param>
    [Theory]
    [InlineData("example.com", true)]
    [InlineData("example.uk.com", true)]
    [InlineData("example.buk", true)]
    [InlineData("example.uk", false)]
    [InlineData("example.co.uk", false)]
    [InlineData("example.org.uk", false)]
    public void TakesAuthCode_Name_IsFalseOnlyBelowUk(string name, bool takes)
    {
        Assert.Equal(takes, new CloudflareDomainName(name).TakesAuthCode);
    }
}
