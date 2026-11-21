using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The availability of a name says why it cannot be registered, and what a premium name costs, in the members the host
/// may read; the flag is the same as before.
/// </summary>
public sealed class CloudflareAvailabilityReasonTests
{
    /// <summary>Asks about a name.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="name">The name.</param>
    /// <returns>The availability the plugin answered.</returns>
    private static async Task<RegistrarAvailability> AskAsync(CloudflareHarness harness, string name)
    {
        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(CloudflareHarness.Connection(), name),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        return Assert.IsType<RegistrarAvailability>(result.Value);
    }

    /// <summary>A name that can be registered has no reason and no premium price.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_RegistrableName_HasNoReasonAndNoPrice()
    {
        var availability = await AskAsync(new CloudflareHarness(), "free.com");

        Assert.True(availability.IsAvailable);
        Assert.Null(availability.Reason);
        Assert.Null(availability.PremiumPrice);
    }

    /// <summary>A name that is taken, or that the account holds, is registered.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_TakenOrHeldName_IsRegistered()
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames["taken.com"] = "domain_unavailable";
        harness.Hold("held.com");

        foreach (var name in new[] { "taken.com", "held.com" })
        {
            var availability = await AskAsync(harness, name);

            Assert.False(availability.IsAvailable, name);
            Assert.Equal(RegistrarAvailabilityReason.Registered, availability.Reason);
            Assert.Null(availability.PremiumPrice);
        }
    }

    /// <summary>A name at the premium tier is premium, not available, and carries the price Cloudflare gives.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_PremiumTier_IsPremiumWithItsPrice()
    {
        var harness = new CloudflareHarness();
        harness.Server.PremiumNames.Add("premium.com");

        var availability = await AskAsync(harness, "premium.com");

        Assert.False(availability.IsAvailable);
        Assert.Equal(RegistrarAvailabilityReason.Premium, availability.Reason);
        Assert.Equal(new RegistrarPremiumPrice("USD", 10.11m, 10.11m), availability.PremiumPrice);
    }

    /// <summary>A premium reason without prices is premium with no price.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_PremiumReason_IsPremiumWithoutAPrice()
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames["priced.com"] = "domain_premium";

        var availability = await AskAsync(harness, "priced.com");

        Assert.False(availability.IsAvailable);
        Assert.Equal(RegistrarAvailabilityReason.Premium, availability.Reason);
        Assert.Null(availability.PremiumPrice);
    }
}
