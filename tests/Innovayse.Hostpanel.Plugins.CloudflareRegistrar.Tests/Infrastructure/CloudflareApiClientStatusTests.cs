using System.Net;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// The reads that tell an earlier order from a new one, and the read that tells what an extension asks of a
/// registration: the address of each, and how the answer is understood.
/// </summary>
public sealed class CloudflareApiClientStatusTests
{
    /// <summary>The path of the registrations of the account in production, below the path of the API.</summary>
    private const string Registrations = "/client/v4/accounts/" + CloudflareHarness.AccountId
        + "/registrar/registrations/example.com";

    /// <summary>The status of a workflow that is still running.</summary>
    private const string RunningWorkflow =
        "{\"success\":true,\"result\":{\"state\":\"in_progress\",\"completed\":false,\"links\":{\"self\":\"/x\"}}}";

    /// <summary>The body of a failed call that says nothing was found.</summary>
    private const string NothingFound =
        "{\"success\":false,\"errors\":[{\"code\":10000,\"message\":\"No workflow found\"}],\"result\":null}";

    /// <summary>The status of a kind of workflow is read at the address the documentation gives for it.</summary>
    /// <param name="kind">The number of the kind.</param>
    /// <param name="segment">The last segment of the address.</param>
    /// <param name="operation">The operation name.</param>
    [Theory]
    [InlineData(
        (int)CloudflareWorkflowKind.Registration,
        "registration-status",
        CloudflareOperations.GetRegistrationStatus)]
    [InlineData(
        (int)CloudflareWorkflowKind.Transfer,
        "transfer-in-status",
        CloudflareOperations.GetTransferStatus)]
    [InlineData((int)CloudflareWorkflowKind.Update, "update-status", CloudflareOperations.GetUpdateStatus)]
    public async Task GetWorkflowAsync_Kind_IsReadAtItsOwnAddress(int kind, string segment, string operation)
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RunningWorkflow);

        var reply = await rig.Client.GetWorkflowAsync(
            rig.Connection,
            rig.Domain,
            (CloudflareWorkflowKind)kind,
            CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(Registrations + "/" + segment, request.PathAndQuery);
        Assert.Equal(string.Empty, request.Prefer);
        Assert.Equal(CloudflareWorkflowState.InProgress, reply.Value.State);
        Assert.True(reply.Value.IsUnderWay);
        Assert.Equal(operation, CloudflareOperations.StatusOf((CloudflareWorkflowKind)kind));
    }

    /// <summary>A domain that never had a workflow of the kind is the absence of one, not an error.</summary>
    [Fact]
    public async Task GetWorkflowAsync_NotFoundWithAFailedEnvelope_IsAbsence()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, NothingFound);

        var reply = await rig.Client.GetWorkflowAsync(
            rig.Connection,
            rig.Domain,
            CloudflareWorkflowKind.Registration,
            CancellationToken.None);

        Assert.Equal(CloudflareRefusal.NotFound, reply.Refusal);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>A 404 that is not the envelope of Cloudflare is not the absence of a workflow.</summary>
    [Fact]
    public async Task GetWorkflowAsync_NotFoundWithoutAnEnvelope_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, "404 page not found");

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetWorkflowAsync(
                rig.Connection,
                rig.Domain,
                CloudflareWorkflowKind.Update,
                CancellationToken.None));
    }

    /// <summary>A status whose state and completed flag disagree is not guessed at.</summary>
    [Fact]
    public async Task GetWorkflowAsync_StateAndFlagDisagree_Throws()
    {
        var body = "{\"success\":true,\"result\":{\"state\":\"succeeded\",\"completed\":false}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetWorkflowAsync(
                rig.Connection,
                rig.Domain,
                CloudflareWorkflowKind.Transfer,
                CancellationToken.None));
    }

    /// <summary>The extension of the name is read below the Registrar of the mode, with its whole suffix.</summary>
    [Fact]
    public async Task GetExtensionAsync_Domain_IsReadAtTheAddressOfItsExtension()
    {
        var body = "{\"success\":true,\"result\":{\"metadata\":{\"name\":\"co.uk\",\"tld\":\"uk\"},"
            + "\"registration_schema\":{\"type\":\"object\",\"properties\":{\"years\":{}}},\"transfer_schema\":{}}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);
        var domain = new CloudflareDomainName("example.co.uk");

        var reply = await rig.Client.GetExtensionAsync(rig.Connection, domain, CancellationToken.None);

        var request = rig.OnlyRequest();
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId + "/registrar/extensions/co.uk",
            request.PathAndQuery);
        Assert.True(reply.Value.CanBeRegistered);
    }

    /// <summary>A schema that defines members the plugin does not send says so, whichever way it lists them.</summary>
    /// <param name="schema">The registration schema.</param>
    /// <param name="contactExtensions">Whether the contact values are expected.</param>
    /// <param name="acknowledgements">Whether the acknowledgements are expected.</param>
    [Theory]
    [InlineData("{\"properties\":{\"contact_extensions\":{\"type\":\"object\"}}}", true, false)]
    [InlineData("{\"properties\":{\"acknowledgements\":{}}}", false, true)]
    [InlineData("{\"required\":[\"domain_name\",\"contact_extensions\"]}", true, false)]
    [InlineData("{\"required\":[\"acknowledgements\"],\"properties\":{\"contact_extensions\":{}}}", true, true)]
    [InlineData("{\"properties\":{\"years\":{}},\"required\":[\"domain_name\"]}", false, false)]
    [InlineData("{}", false, false)]
    public async Task GetExtensionAsync_Schema_SaysWhatTheRegistrationNeeds(
        string schema,
        bool contactExtensions,
        bool acknowledgements)
    {
        var body = "{\"success\":true,\"result\":{\"registration_schema\":" + schema + "}}";
        var rig = ClientRig.Answering(HttpStatusCode.OK, body);

        var reply = await rig.Client.GetExtensionAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(contactExtensions, reply.Value.NeedsContactExtensions);
        Assert.Equal(acknowledgements, reply.Value.NeedsAcknowledgements);
        Assert.Equal(!contactExtensions && !acknowledgements, reply.Value.CanBeRegistered);
    }

    /// <summary>An extension without a registration schema is not guessed at.</summary>
    [Fact]
    public async Task GetExtensionAsync_AnswerWithoutASchema_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, "{\"success\":true,\"result\":{\"metadata\":{}}}");

        var thrown = await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => rig.Client.GetExtensionAsync(rig.Connection, rig.Domain, CancellationToken.None));

        Assert.Equal(CloudflareFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>An extension Cloudflare does not know is the absence of one.</summary>
    [Fact]
    public async Task GetExtensionAsync_NotFoundWithAFailedEnvelope_IsAbsence()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, NothingFound);

        var reply = await rig.Client.GetExtensionAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(CloudflareRefusal.NotFound, reply.Refusal);
    }

    /// <summary>The status reads follow the mode: in test mode they go to the sandbox.</summary>
    [Fact]
    public async Task GetWorkflowAsync_TestMode_IsReadInTheSandbox()
    {
        var rig = ClientRig.Answering(HttpStatusCode.OK, RunningWorkflow);
        var connection = CloudflareHarness.CheckedConnection(true);

        await rig.Client.GetWorkflowAsync(
            connection,
            rig.Domain,
            CloudflareWorkflowKind.Update,
            CancellationToken.None);

        Assert.Equal(
            "/client/v4/accounts/" + CloudflareHarness.AccountId
            + "/registrar-sandbox/registrations/example.com/update-status",
            rig.OnlyRequest().PathAndQuery);
    }
}
