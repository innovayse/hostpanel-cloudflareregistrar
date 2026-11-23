using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// Domain name suggestions from the search of the Registrar API: only names that can be registered at the standard
/// tier, in the extensions asked for, at most as many as the host wants, from one read only call.
/// </summary>
public sealed class CloudflareSuggestionsTests
{
    /// <summary>Builds an entry of the search as Cloudflare writes it.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="registrable">Whether the name can be registered.</param>
    /// <param name="tier">The tier word, or null.</param>
    /// <returns>The entry.</returns>
    private static JsonObject Entry(string name, bool registrable = true, string? tier = "standard")
    {
        var entry = new JsonObject { ["name"] = name, ["registrable"] = registrable };
        if (tier is not null)
        {
            entry["tier"] = tier;
            entry["pricing"] = new JsonObject
            {
                ["currency"] = "USD",
                ["registration_cost"] = "8.57",
                ["renewal_cost"] = "8.57",
            };
        }

        return entry;
    }

    /// <summary>Builds the context of a search.</summary>
    /// <param name="query">The term.</param>
    /// <param name="limit">The most names wanted.</param>
    /// <param name="tlds">The extensions wanted.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    private static RegistrarSuggestionsContext Ask(
        string query = "coffee",
        int limit = 10,
        string[]? tlds = null,
        bool testMode = false)
    {
        return new RegistrarSuggestionsContext(CloudflareHarness.Connection(testMode), query, tlds ?? [], limit);
    }

    /// <summary>The names that can be registered are offered with no price, and the search changes nothing.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_RegistrableNames_AreOfferedInOrderAndChangeNothing()
    {
        var harness = new CloudflareHarness();
        harness.Server.SearchEntries.AddRange(
            [Entry("coffee.com"), Entry("coffee.dev"), Entry("coffee.net", registrable: false, tier: null)]);

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[] { new RegistrarSuggestion("coffee.com", null), new RegistrarSuggestion("coffee.dev", null) },
            result.Value);
        var request = Assert.Single(harness.Server.Requests);
        Assert.Equal(
            "accounts/" + CloudflareHarness.AccountId + "/registrar/domain-search",
            request.RoutePath);
        Assert.Contains("q=coffee", request.Route, StringComparison.Ordinal);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A premium name is not offered, because the API does not register it.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_PremiumName_IsNotOffered()
    {
        var harness = new CloudflareHarness();
        harness.Server.SearchEntries.AddRange([Entry("coffee.com", tier: "premium"), Entry("coffee.dev")]);

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(), CancellationToken.None);

        Assert.Equal("coffee.dev", Assert.Single(result.Value ?? []).DomainName);
    }

    /// <summary>
    /// The extensions the host asked for filter the names, and the limit is the one asked of Cloudflare.
    /// </summary>
    [Fact]
    public async Task GetSuggestionsAsync_ExtensionsAndLimit_FilterAndCapTheNames()
    {
        var harness = new CloudflareHarness();
        harness.Server.SearchEntries.AddRange(
            [Entry("a.com"), Entry("b.dev"), Entry("c.com"), Entry("d.co.uk"), Entry("e.com")]);

        var onlyCom = await harness.Plugin.GetSuggestionsAsync(Ask(tlds: ["com"]), CancellationToken.None);
        var capped = await harness.Plugin.GetSuggestionsAsync(Ask(limit: 2), CancellationToken.None);
        var filtered = await harness.Plugin.GetSuggestionsAsync(
            Ask(limit: 3, tlds: ["com", "co.uk"]),
            CancellationToken.None);

        Assert.Equal(new[] { "a.com", "c.com", "e.com" }, Names(onlyCom));
        Assert.Equal(new[] { "a.com", "b.dev" }, Names(capped));

        // The search has no extension filter, so the extensions narrow what Cloudflare returned for the limit.
        Assert.Equal(new[] { "a.com", "c.com" }, Names(filtered));
        Assert.EndsWith("limit=3", harness.Server.Requests[^1].Route, StringComparison.Ordinal);
    }

    /// <summary>Reads the domain names of a result.</summary>
    /// <param name="result">The result of a search.</param>
    /// <returns>The names, in order.</returns>
    private static IEnumerable<string> Names(
        ValueResult<IReadOnlyList<RegistrarSuggestion>, RegistrarRefusalReason> result)
    {
        return (result.Value ?? []).Select(suggestion => suggestion.DomainName);
    }

    /// <summary>A search with nothing to offer is an empty list, not a refusal.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_NothingFound_IsAnEmptyList()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value ?? [new RegistrarSuggestion("x.test", null)]);
    }

    /// <summary>A term with spaces is sent escaped as one value.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_TermWithSpaces_IsSentEscaped()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.GetSuggestionsAsync(Ask(" my shop ", limit: 5), CancellationToken.None);

        Assert.EndsWith(
            "domain-search?q=my%20shop&limit=5",
            Assert.Single(harness.Server.Requests).Route,
            StringComparison.Ordinal);
    }

    /// <summary>The search is not in the sandbox, so test mode is not supported and nothing is sent.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_TestMode_IsNotSupportedAndSendsNothing()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.GetSuggestionsAsync(Ask(testMode: true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A term that is empty or too long, and a limit below one, are refused and never sent.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_TermOrLimitThatCannotBeUsed_IsRefusedWithoutSendingAnything()
    {
        var harness = new CloudflareHarness();

        var empty = await harness.Plugin.GetSuggestionsAsync(Ask("   "), CancellationToken.None);
        var tooLong = await harness.Plugin.GetSuggestionsAsync(Ask(new string('a', 254)), CancellationToken.None);
        var noLimit = await harness.Plugin.GetSuggestionsAsync(Ask(limit: 0), CancellationToken.None);

        Assert.All(
            new[] { empty, tooLong, noLimit },
            result =>
            {
                Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
                Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
            });
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account that is not configured, and a token Cloudflare does not accept, are access denied.</summary>
    [Fact]
    public async Task GetSuggestionsAsync_NotConfiguredOrRejectedToken_IsAccessDenied()
    {
        var harness = new CloudflareHarness();
        var notConfigured = CloudflareHarness.Connection() with { ApiKey = null };
        var wrong = CloudflareHarness.Connection() with { ApiKey = "wrong" };

        var first = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(notConfigured, "coffee", [], 5),
            CancellationToken.None);
        Assert.Empty(harness.Server.Requests);
        var second = await harness.Plugin.GetSuggestionsAsync(
            new RegistrarSuggestionsContext(wrong, "coffee", [], 5),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, first.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, second.Reason);
    }
}
