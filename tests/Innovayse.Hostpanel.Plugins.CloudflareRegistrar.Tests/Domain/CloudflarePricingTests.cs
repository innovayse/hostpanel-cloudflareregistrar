using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>The decimal texts of a domain check become exact amounts, in one place, and nothing is rounded.</summary>
public sealed class CloudflarePricingTests
{
    /// <summary>The prices are read exactly, with the currency in upper case.</summary>
    [Fact]
    public void TryRead_Prices_AreExact()
    {
        var price = CloudflarePricing.TryRead("usd", "8.57", "10.125");

        Assert.Equal(new RegistrarPremiumPrice("USD", 8.57m, 10.125m), price);
    }

    /// <summary>A renewal Cloudflare does not give is no renewal price.</summary>
    [Fact]
    public void TryRead_WithoutRenewal_HasNoRenewalPrice()
    {
        Assert.Equal(new RegistrarPremiumPrice("EUR", 100m, null), CloudflarePricing.TryRead("EUR", "100", null));
    }

    /// <summary>A currency that is not three letters, and an amount that is not a plain number, are not read.</summary>
    /// <param name="currency">The currency.</param>
    /// <param name="registration">The registration cost.</param>
    /// <param name="renewal">The renewal cost.</param>
    [Theory]
    [InlineData(null, "8.57", "8.57")]
    [InlineData("US", "8.57", "8.57")]
    [InlineData("US1", "8.57", "8.57")]
    [InlineData("USD", null, "8.57")]
    [InlineData("USD", "", "8.57")]
    [InlineData("USD", "-8.57", "8.57")]
    [InlineData("USD", "1,000.50", "8.57")]
    [InlineData("USD", "8,57", "8.57")]
    [InlineData("USD", "8.57", "free")]
    public void TryRead_Unreadable_IsNull(string? currency, string? registration, string? renewal)
    {
        Assert.Null(CloudflarePricing.TryRead(currency, registration, renewal));
    }
}
