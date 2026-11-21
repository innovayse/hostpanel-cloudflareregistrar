using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// What the host may send with an order and the Registrar API has no member for: registry attributes are refused, and
/// the role contacts, the term of a transfer and the acceptance of the terms are left out on purpose.
/// </summary>
public sealed class CloudflareOrderOptionsTests
{
    /// <summary>The domain the tests order.</summary>
    private const string Name = "example.com";

    /// <summary>The path of the registrations of the account in production, below the path of the API.</summary>
    private const string Registrations = "accounts/" + CloudflareHarness.AccountId + "/registrar/registrations";

    /// <summary>The registry attributes of an extension that needs some, by the registry's own key.</summary>
    private static readonly Dictionary<string, string> Attributes = new() { ["nexus_category"] = "C11" };

    /// <summary>Builds the registration of the host.</summary>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Register()
    {
        return new RegistrarRegisterContext(
            CloudflareHarness.Connection(),
            Name,
            1,
            false,
            false,
            [],
            FakeContacts.Host());
    }

    /// <summary>Builds the transfer of the host.</summary>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext Transfer()
    {
        return new RegistrarTransferContext(
            CloudflareHarness.Connection(),
            Name,
            "AUTH-1",
            false,
            FakeContacts.Host());
    }

    /// <summary>Reads the body of the one call that started a registration or a transfer.</summary>
    /// <param name="harness">The harness the order ran in.</param>
    /// <param name="path">The path of the call, below the path of the API.</param>
    /// <returns>The body as text.</returns>
    private static string BodyOf(CloudflareHarness harness, string path)
    {
        return Assert.Single(harness.Server.Changes, request => request.RoutePath == path).Body;
    }

    /// <summary>A registration with registry attributes is refused and nothing is sent, so nothing is bought.</summary>
    [Fact]
    public async Task RegisterAsync_WithExtendedAttributes_IsRefusedBeforeAnythingIsSent()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.RegisterAsync(
            Register() with { ExtendedAttributes = Attributes },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A transfer with registry attributes is refused too, because the call has no member for them.</summary>
    [Fact]
    public async Task TransferAsync_WithExtendedAttributes_IsRefusedBeforeAnythingIsSent()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.TransferAsync(
            Transfer() with { ExtendedAttributes = Attributes },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The same order without attributes is placed, so the refusal is about the attributes only.</summary>
    [Fact]
    public async Task RegisterAsync_WithoutExtendedAttributes_IsPlaced()
    {
        var harness = new CloudflareHarness();

        var result = await harness.Plugin.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>The role contacts are not sent: the body has the registrant alone.</summary>
    [Fact]
    public async Task RegisterAsync_WithRoleContacts_SendsTheRegistrantAlone()
    {
        var harness = new CloudflareHarness();
        var roles = new RegistrarRoleContacts(
            FakeContacts.Host("Adminfirst"),
            FakeContacts.Host("Techfirst"),
            FakeContacts.Host("Billfirst"));

        await harness.Plugin.RegisterAsync(Register() with { RoleContacts = roles }, CancellationToken.None);

        var body = BodyOf(harness, Registrations);
        var contacts = Assert.IsType<JsonObject>(JsonNode.Parse(body)?["contacts"]);
        Assert.Equal(new[] { "registrant" }, contacts.Select(member => member.Key));
        Assert.DoesNotContain("Adminfirst", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Techfirst", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Billfirst", body, StringComparison.Ordinal);
    }

    /// <summary>The role contacts are not sent with a transfer either.</summary>
    [Fact]
    public async Task TransferAsync_WithRoleContacts_SendsTheRegistrantAlone()
    {
        var harness = new CloudflareHarness();
        var roles = new RegistrarRoleContacts(FakeContacts.Host("Adminfirst"), null, FakeContacts.Host("Billfirst"));

        await harness.Plugin.TransferAsync(Transfer() with { RoleContacts = roles }, CancellationToken.None);

        var body = BodyOf(harness, Registrations + "/" + Name + "/transfer-in");
        var contacts = Assert.IsType<JsonObject>(JsonNode.Parse(body)?["contacts"]);
        Assert.Equal(new[] { "registrant" }, contacts.Select(member => member.Key));
        Assert.DoesNotContain("Adminfirst", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The term of a transfer is not sent: the call has no term, so the body is the same whatever it is.
    /// </summary>
    [Fact]
    public async Task TransferAsync_WithAnotherTerm_SendsTheSameBody()
    {
        var path = Registrations + "/" + Name + "/transfer-in";
        var oneYear = new CloudflareHarness();
        var twoYears = new CloudflareHarness();

        await oneYear.Plugin.TransferAsync(Transfer() with { Years = 1 }, CancellationToken.None);
        await twoYears.Plugin.TransferAsync(Transfer() with { Years = 2 }, CancellationToken.None);

        Assert.Equal(BodyOf(oneYear, path), BodyOf(twoYears, path));
    }

    /// <summary>
    /// The acceptance of the terms is not sent, and its address, which is personal data, goes nowhere.
    /// </summary>
    [Fact]
    public async Task OrdersWithAnAgreement_DoNotSendTheAddressOfTheEndUser()
    {
        var harness = new CloudflareHarness();
        var accepted = new DateTimeOffset(2026, 11, 12, 9, 0, 0, TimeSpan.Zero);
        var agreement = new RegistrarAgreement("203.0.113.77", accepted);

        await harness.Plugin.RegisterAsync(Register() with { Agreement = agreement }, CancellationToken.None);
        await harness.Plugin.TransferAsync(
            Transfer() with { DomainName = "other.example.com", Agreement = agreement },
            CancellationToken.None);

        Assert.All(
            harness.Server.Requests,
            request => Assert.DoesNotContain(
                "203.0.113.77",
                request.PathAndQuery + request.Body,
                StringComparison.Ordinal));
        Assert.Equal(2, harness.Server.Changes.Count);
    }
}
