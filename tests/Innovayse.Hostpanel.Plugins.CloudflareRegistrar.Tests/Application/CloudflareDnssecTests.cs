using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// The DNSSEC of a domain: Cloudflare publishes the record itself, so the plugin reads it and switches DNSSEC off, and
/// a repeat finds the work done.
/// </summary>
public sealed class CloudflareDnssecTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>
    /// The record the fake publishes while DNSSEC is active: its algorithm 13 and digest type 2 are the numbers the
    /// fake writes as the texts <c>13</c> and <c>2</c>.
    /// </summary>
    private static readonly RegistrarDsRecord Published = new(FakeDnssec.KeyTag, 13, 2, FakeDnssec.Digest);

    /// <summary>Builds a harness that holds the domain and its zone, with DNSSEC in a status.</summary>
    /// <param name="status">The status word of the DNSSEC.</param>
    /// <returns>The harness.</returns>
    private static CloudflareHarness WithZone(string status)
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);
        harness.Server.AddZone(Name);
        harness.Server.DnssecOf(Name).Status = status;
        return harness;
    }

    /// <summary>Builds the context of a change.</summary>
    /// <param name="records">The records wanted.</param>
    /// <param name="testMode">Whether the sandbox was asked for.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnssecContext Set(RegistrarDsRecord[] records, bool testMode = false)
    {
        return new RegistrarDnssecContext(
            CloudflareHarness.Connection(testMode),
            CloudflareHarness.DomainOf(Name),
            records);
    }

    /// <summary>An active DNSSEC reads as the one record Cloudflare publishes.</summary>
    [Fact]
    public async Task GetDnssecAsync_Active_ReadsThePublishedRecord()
    {
        var harness = WithZone("active");

        var result = await harness.Plugin.GetDnssecAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(Published, Assert.Single(result.Value ?? []));
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A DNSSEC that is off reads as no record.</summary>
    [Fact]
    public async Task GetDnssecAsync_Disabled_ReadsNoRecord()
    {
        var harness = WithZone("disabled");

        var result = await harness.Plugin.GetDnssecAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value ?? [Published]);
    }

    /// <summary>A domain the account does not hold, and one without a zone, are not found.</summary>
    [Fact]
    public async Task DnssecOperations_DomainWithoutAZone_AreNotFound()
    {
        var harness = new CloudflareHarness();
        harness.Hold(Name);

        var read = await harness.Plugin.GetDnssecAsync(CloudflareHarness.ContextOf(Name), CancellationToken.None);
        var unknown = await harness.Plugin.SetDnssecAsync(
            new RegistrarDnssecContext(
                CloudflareHarness.Connection(),
                CloudflareHarness.DomainOf("unknown.example.test"),
                []),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, read.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The zone API has no sandbox: in test mode both operations are not supported and send nothing.</summary>
    [Fact]
    public async Task DnssecOperations_TestMode_AreNotSupportedAndSendNothing()
    {
        var harness = WithZone("active");

        var read = await harness.Plugin.GetDnssecAsync(
            CloudflareHarness.ContextOf(Name, testMode: true),
            CancellationToken.None);
        var set = await harness.Plugin.SetDnssecAsync(Set([], testMode: true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, read.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, set.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The empty list switches DNSSEC off once, and the repeat finds it off.</summary>
    [Fact]
    public async Task SetDnssecAsync_EmptyListOnAnActiveDnssec_SwitchesItOffOnce()
    {
        var harness = WithZone("active");

        var first = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);
        var repeat = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal("disabled", harness.Server.DnssecOf(Name).Status);
        var change = Assert.Single(harness.Server.Changes);
        Assert.Equal(HttpMethod.Patch, change.Method);
        Assert.Equal("{\"status\":\"disabled\"}", change.Body);
    }

    /// <summary>A switch off that Cloudflare finishes later is done: the repeat finds it being switched off.</summary>
    [Fact]
    public async Task SetDnssecAsync_SwitchOffThatIsPending_IsDoneAndTheRepeatFindsItBeingSwitchedOff()
    {
        var harness = WithZone("active");
        harness.Server.DnssecOf(Name).StatusAfterDisable = "pending-disabled";

        var first = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);
        var repeat = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A DNSSEC that is pending is switched off too, because it is not off yet.</summary>
    [Fact]
    public async Task SetDnssecAsync_EmptyListOnAPendingDnssec_SwitchesItOff()
    {
        var harness = WithZone("pending");

        var result = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A DNSSEC that is already off, or being switched off, needs no change.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("disabled")]
    [InlineData("pending-disabled")]
    public async Task SetDnssecAsync_EmptyListOnADnssecThatIsOff_IsAlreadyApplied(string status)
    {
        var harness = WithZone(status);

        var result = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The record Cloudflare publishes is already what is wanted, whatever the case of the digest.</summary>
    [Fact]
    public async Task SetDnssecAsync_ThePublishedRecord_IsAlreadyApplied()
    {
        var harness = WithZone("active");
        var wanted = Published with { Digest = FakeDnssec.Digest.ToLowerInvariant() };

        var result = await harness.Plugin.SetDnssecAsync(Set([wanted]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// Any other record is not supported, because Cloudflare chooses the records, and so is a record when DNSSEC is
    /// off:
    /// the plugin never switches it on.
    /// </summary>
    [Fact]
    public async Task SetDnssecAsync_AnyOtherRecord_IsNotSupportedAndChangesNothing()
    {
        var active = WithZone("active");
        var off = WithZone("disabled");

        var other = await active.Plugin.SetDnssecAsync(Set([Published with { KeyTag = 1 }]), CancellationToken.None);
        var enable = await off.Plugin.SetDnssecAsync(Set([Published]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, other.Outcome);
        Assert.Equal(PanelOperationOutcome.NotSupported, enable.Outcome);
        Assert.Empty(active.Server.Changes);
        Assert.Empty(off.Server.Changes);
        Assert.Equal("disabled", off.Server.DnssecOf(Name).Status);
    }

    /// <summary>A switch off whose answer is lost has been made; the repeat finds it done.</summary>
    [Fact]
    public async Task SetDnssecAsync_AnswerLost_TheRepeatFindsTheWorkDone()
    {
        var harness = WithZone("active");
        harness.Server.LoseAnswerWhen = request => request.Method == HttpMethod.Patch;

        await Assert.ThrowsAsync<CloudflareUnavailableException>(
            () => harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None));
        harness.Server.LoseAnswerWhen = null;
        var repeat = await harness.Plugin.SetDnssecAsync(Set([]), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>A token Cloudflare does not accept is refused as access denied on both operations.</summary>
    [Fact]
    public async Task DnssecOperations_RejectedToken_AreRefusedAsAccessDenied()
    {
        var harness = WithZone("active");
        var wrong = CloudflareHarness.Connection() with { ApiKey = "wrong" };

        var read = await harness.Plugin.GetDnssecAsync(
            new RegistrarDomainContext(wrong, CloudflareHarness.DomainOf(Name)),
            CancellationToken.None);
        var set = await harness.Plugin.SetDnssecAsync(
            new RegistrarDnssecContext(wrong, CloudflareHarness.DomainOf(Name), []),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, read.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, set.Reason);
    }
}
