using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The list of the domains the account holds: Cloudflare pages by cursor, the host follows the cursor to the end, and
/// every registration comes once.
/// </summary>
public sealed class CloudflareDomainListTests
{
    /// <summary>The path of the registrations of the account in production, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>Builds the context of a page.</summary>
    /// <param name="cursor">The cursor of the page wanted, or null for the first.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    private static RegistrarDomainListContext Page(string? cursor, bool testMode = false)
    {
        return new RegistrarDomainListContext(CloudflareHarness.Connection(testMode), cursor);
    }

    /// <summary>Walking the cursor to the end gives every domain exactly once, one request for each page.</summary>
    [Fact]
    public async Task ListDomainsAsync_SeveralPages_WalkToTheEndAndGiveEveryDomainOnce()
    {
        var harness = new CloudflareHarness();
        var held = Enumerable.Range(1, 120)
            .Select(number => string.Create(CultureInfo.InvariantCulture, $"d{number:D3}.example.test"))
            .ToList();
        foreach (var name in held)
        {
            harness.Hold(name);
        }

        var listed = new List<string>();
        string? cursor = null;
        do
        {
            var result = await harness.Plugin.ListDomainsAsync(Page(cursor), CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
            listed.AddRange(result.Value?.Domains.Select(domain => domain.Domain.Name) ?? []);
            cursor = result.Value?.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal(held, listed);
        Assert.Equal(3, harness.Server.Requests.Count);
        var first = "/client/v4/" + Registrations + "?per_page=50";
        Assert.Equal(first, harness.Server.Requests[0].PathAndQuery);
        Assert.Equal(first + "&cursor=next-50", harness.Server.Requests[1].PathAndQuery);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// The reference of a listed domain is its lower case name, and the expiry is the one Cloudflare shows.
    /// </summary>
    [Fact]
    public async Task ListDomainsAsync_Domain_HasTheLowerCaseNameAsReferenceAndTheExpiry()
    {
        var harness = new CloudflareHarness();
        var expiry = new DateTimeOffset(2028, 2, 3, 0, 0, 0, TimeSpan.Zero);
        harness.Hold("Mixed.Example.Test", registration => registration.ExpiresAt = expiry);

        var result = await harness.Plugin.ListDomainsAsync(Page(null), CancellationToken.None);

        var listed = Assert.Single(result.Value?.Domains ?? []);
        Assert.Equal(new RegistrarDomain("mixed.example.test", "mixed.example.test"), listed.Domain);
        Assert.Equal(expiry, listed.ExpiresAt);
    }

    /// <summary>An account that holds nothing gives an empty last page.</summary>
    [Fact]
    public async Task ListDomainsAsync_EmptyAccount_IsAnEmptyLastPage()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.ListDomainsAsync(Page(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var page = Assert.IsType<RegistrarDomainPage>(result.Value);
        Assert.Empty(page.Domains);
        Assert.Null(page.NextCursor);
    }

    /// <summary>The sandbox has the same list, so test mode reads it from the sandbox path.</summary>
    [Fact]
    public async Task ListDomainsAsync_TestMode_ReadsTheSandbox()
    {
        var harness = new CloudflareHarness();

        await harness.Plugin.ListDomainsAsync(Page(null, testMode: true), CancellationToken.None);

        Assert.Equal(
            "accounts/" + CloudflareHarness.AccountId + "/registrar-sandbox/registrations",
            Assert.Single(harness.Server.Requests).RoutePath);
    }

    /// <summary>
    /// A cursor that is empty or longer than the documented 256 characters is refused and never sent.
    /// </summary>
    /// <param name="length">The length of the cursor.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public async Task ListDomainsAsync_CursorThatCannotBeOne_IsRefusedWithoutSendingAnything(int length)
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.ListDomainsAsync(Page(new string('c', length)), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account that is not configured is refused as access denied and sends nothing.</summary>
    [Fact]
    public async Task ListDomainsAsync_AccountNotConfigured_IsAccessDeniedAndSendsNothing()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarDomainListContext(CloudflareHarness.Connection() with { ApiKey = null }, null);

        var result = await harness.Plugin.ListDomainsAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A token Cloudflare does not accept is refused as access denied.</summary>
    [Fact]
    public async Task ListDomainsAsync_RejectedToken_IsAccessDenied()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarDomainListContext(CloudflareHarness.Connection() with { ApiKey = "wrong" }, null);

        var result = await harness.Plugin.ListDomainsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>Rate limiting and a server error throw, so the host retries.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ListDomainsAsync_RateLimitOrServerError_Throws(HttpStatusCode status)
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(status, "{}");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.ListDomainsAsync(Page(null), CancellationToken.None));
    }
}
