using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>A workflow is read strictly: a documented state that agrees with its completed flag.</summary>
public sealed class CloudflareWorkflowReaderTests
{
    /// <summary>The expiry of the finished registration some tests carry.</summary>
    private static readonly DateTimeOffset Expiry = new(2027, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>Builds a registration the way a succeeded workflow carries it.</summary>
    /// <returns>The context.</returns>
    private static CloudflareWorkflowContextWire Context()
    {
        return new CloudflareWorkflowContextWire(
            new CloudflareRegistrationWire("example.com", "active", Expiry, false, "redaction", true));
    }

    /// <summary>Every documented state is understood together with the completed flag that belongs to it.</summary>
    /// <param name="state">The state word.</param>
    /// <param name="completed">The completed flag.</param>
    /// <param name="expected">The number of the state.</param>
    [Theory]
    [InlineData("pending", false, (int)CloudflareWorkflowState.Pending)]
    [InlineData("in_progress", false, (int)CloudflareWorkflowState.InProgress)]
    [InlineData("action_required", false, (int)CloudflareWorkflowState.ActionRequired)]
    [InlineData("blocked", false, (int)CloudflareWorkflowState.Blocked)]
    [InlineData("succeeded", true, (int)CloudflareWorkflowState.Succeeded)]
    [InlineData("failed", true, (int)CloudflareWorkflowState.Failed)]
    public void Read_DocumentedState_IsUnderstood(string state, bool completed, int expected)
    {
        var workflow = CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire(state, completed, null));

        Assert.Equal((CloudflareWorkflowState)expected, workflow.State);
    }

    /// <summary>A succeeded workflow carries the expiry of the finished registration when the answer has it.</summary>
    [Fact]
    public void Read_SucceededWithRegistration_CarriesTheExpiry()
    {
        var workflow = CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire("succeeded", true, Context()));

        Assert.Equal(Expiry, workflow.ExpiresAt);
    }

    /// <summary>A workflow that has not succeeded has no expiry, whatever its context says.</summary>
    [Fact]
    public void Read_NotSucceeded_HasNoExpiry()
    {
        var wire = new CloudflareWorkflowWire("in_progress", false, Context());

        var workflow = CloudflareWorkflowReader.Read("Test", wire);

        Assert.Null(workflow.ExpiresAt);
    }

    /// <summary>An unknown state, a missing flag or a state and a flag that disagree are refused.</summary>
    [Fact]
    public void Read_UnknownMissingOrContradictory_Throws()
    {
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire("done", true, null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire(null, true, null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire("succeeded", null, null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire("succeeded", false, null)));
        Assert.Throws<CloudflareUnavailableException>(
            () => CloudflareWorkflowReader.Read("Test", new CloudflareWorkflowWire("blocked", true, null)));
    }
}
