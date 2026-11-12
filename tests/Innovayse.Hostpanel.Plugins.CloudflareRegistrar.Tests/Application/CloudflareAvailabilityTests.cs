using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>Checking a name: one read only call, and the refusals only for the reasons Cloudflare documents.</summary>
public sealed class CloudflareAvailabilityTests
{
    /// <summary>The name the tests ask about.</summary>
    private const string Name = "example.com";

    /// <summary>Builds the context of a check.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The context.</returns>
    private static RegistrarAvailabilityContext Check(string name = Name)
    {
        return new RegistrarAvailabilityContext(CloudflareHarness.Connection(), name);
    }

    /// <summary>A name that can be registered is available, and the check is a read only post.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_RegistrableName_IsAvailableAndChangesNothing()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.CheckAvailabilityAsync(Check(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.IsAvailable);
        var request = Assert.Single(harness.Server.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("accounts/" + CloudflareHarness.AccountId + "/registrar/domain-check", request.RoutePath);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A taken name, a name the account holds and a premium name are not available.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_TakenHeldOrPremiumName_IsNotAvailable()
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames["taken.com"] = "domain_unavailable";
        harness.Server.UnavailableNames["priced.com"] = "domain_premium";
        harness.Server.PremiumNames.Add("premium.com");
        harness.Hold("held.com");

        foreach (var name in new[] { "taken.com", "priced.com", "premium.com", "held.com" })
        {
            var result = await harness.Plugin.CheckAvailabilityAsync(Check(name), CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
            Assert.False(result.Value?.IsAvailable, name);
        }
    }

    /// <summary>An extension the API does not sell is refused as a top level domain that is not supported.</summary>
    /// <param name="reason">The reason word of the check.</param>
    [Theory]
    [InlineData("extension_not_supported_via_api")]
    [InlineData("extension_not_supported")]
    [InlineData("extension_disallows_registration")]
    public async Task CheckAvailabilityAsync_ExtensionNotSold_IsRefusedAsTldNotSupported(string reason)
    {
        var harness = new CloudflareHarness();
        harness.Server.UnavailableNames["name.uk"] = reason;

        var result = await harness.Plugin.CheckAvailabilityAsync(Check("name.uk"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
    }

    /// <summary>A name that cannot be a domain, and an account that is not configured, send nothing.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_BadNameOrUnconfiguredAccount_SendsNothing()
    {
        var harness = new CloudflareHarness();

        var badName = await harness.Plugin.CheckAvailabilityAsync(Check("a b"), CancellationToken.None);
        var noToken = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(CloudflareHarness.Connection() with { ApiKey = null }, Name),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, badName.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, noToken.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A token Cloudflare rejects is an access refusal.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_WrongToken_IsRefusedAsAccessDenied()
    {
        var harness = new CloudflareHarness();
        var context = new RegistrarAvailabilityContext(CloudflareHarness.Connection() with { ApiKey = "wrong" }, Name);

        var result = await harness.Plugin.CheckAvailabilityAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>An answer without an entry for the name is not guessed at: the plugin throws.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_AnswerWithoutTheName_Throws()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.OK, "{\"success\":true,\"result\":{\"domains\":[]}}");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.CheckAvailabilityAsync(Check(), CancellationToken.None));
    }

    /// <summary>
    /// A domain check that Cloudflare rejects with one of its documented codes is a refusal of the extension, not an
    /// exception.
    /// </summary>
    /// <param name="code">The documented code of the rejection.</param>
    [Theory]
    [InlineData(1006)]
    [InlineData(1007)]
    [InlineData(1008)]
    public async Task CheckAvailabilityAsync_CheckRejectedWithADocumentedCode_IsRefusedAsTldNotSupported(int code)
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.BadRequest,
            "{\"success\":false,\"errors\":[{\"code\":" + code + ",\"message\":\"rejected\"}],\"result\":null}");

        var result = await harness.Plugin.CheckAvailabilityAsync(Check(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
    }

    /// <summary>A rejection with a code the table does not hold is not a refusal: the plugin throws.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_CheckRejectedWithAnUnknownCode_Throws()
    {
        var harness = new CloudflareHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.BadRequest,
            "{\"success\":false,\"errors\":[{\"code\":10000,\"message\":\"None of the provided domains\"}]}");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.CheckAvailabilityAsync(Check(), CancellationToken.None));
    }
}
