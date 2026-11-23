using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Application;

/// <summary>
/// Every refusal of Cloudflare and every documented reason has its place in the contract, and a value that is none of
/// them is not mapped by a silent default: it throws.
/// </summary>
public sealed class CloudflareOutcomesTests
{
    /// <summary>The reason of the contract each refusal becomes.</summary>
    private static readonly Dictionary<CloudflareRefusal, RegistrarRefusalReason> Refusals = new()
    {
        [CloudflareRefusal.AccessDenied] = RegistrarRefusalReason.AccessDenied,
        [CloudflareRefusal.NotFound] = RegistrarRefusalReason.Other,
        [CloudflareRefusal.NoSandbox] = RegistrarRefusalReason.Other,
        [CloudflareRefusal.DomainRejected] = RegistrarRefusalReason.TldNotSupported,
    };

    /// <summary>The reason of the contract each reason of a domain check becomes.</summary>
    private static readonly Dictionary<CloudflareUnavailableReason, RegistrarRefusalReason> Registrations = new()
    {
        [CloudflareUnavailableReason.DomainUnavailable] = RegistrarRefusalReason.DomainUnavailable,
        [CloudflareUnavailableReason.DomainPremium] = RegistrarRefusalReason.DomainUnavailable,
        [CloudflareUnavailableReason.ExtensionNotSupportedViaApi] = RegistrarRefusalReason.TldNotSupported,
        [CloudflareUnavailableReason.ExtensionNotSupported] = RegistrarRefusalReason.TldNotSupported,
        [CloudflareUnavailableReason.ExtensionDisallowsRegistration] = RegistrarRefusalReason.TldNotSupported,
    };

    /// <summary>Each refusal becomes the reason of the contract that fits it, and none is left out.</summary>
    [Fact]
    public void ReasonOf_EveryRefusal_IsTheReasonOfTheContract()
    {
        Assert.Equal(Enum.GetValues<CloudflareRefusal>().Length, Refusals.Count);
        Assert.All(Refusals, pair => Assert.Equal(pair.Value, CloudflareOutcomes.ReasonOf(pair.Key)));
    }

    /// <summary>Each reason of a domain check becomes the reason of the contract that fits it.</summary>
    [Fact]
    public void RegistrationReasonOf_EveryReason_IsTheReasonOfTheContract()
    {
        Assert.Equal(Enum.GetValues<CloudflareUnavailableReason>().Length, Registrations.Count);
        Assert.All(Registrations, pair => Assert.Equal(pair.Value, CloudflareOutcomes.RegistrationReasonOf(pair.Key)));
    }

    /// <summary>
    /// A taken name is registered and a premium name is premium; no other reason is answered as a value.
    /// </summary>
    [Fact]
    public void AvailabilityReasonOf_ReasonsAnsweredAsValues_AreRegisteredAndPremium()
    {
        Assert.Equal(
            RegistrarAvailabilityReason.Registered,
            CloudflareOutcomes.AvailabilityReasonOf(CloudflareUnavailableReason.DomainUnavailable));
        Assert.Equal(
            RegistrarAvailabilityReason.Premium,
            CloudflareOutcomes.AvailabilityReasonOf(CloudflareUnavailableReason.DomainPremium));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CloudflareOutcomes.AvailabilityReasonOf(CloudflareUnavailableReason.ExtensionNotSupported));
    }

    /// <summary>
    /// Every reason of a transfer check is sorted: the code first, then the extension, then everything else is a
    /// transfer that is not allowed. A single reason of each kind decides.
    /// </summary>
    [Fact]
    public void TransferReasonOf_EveryReason_IsSortedIntoOneOfThreeKinds()
    {
        foreach (var reason in Enum.GetValues<CloudflareTransferReason>())
        {
            var expected = reason switch
            {
                CloudflareTransferReason.InvalidAuthCode => RegistrarRefusalReason.EppCodeInvalid,
                CloudflareTransferReason.InvalidAuthCodeFormat => RegistrarRefusalReason.EppCodeInvalid,
                CloudflareTransferReason.ExtensionNotSupportedViaApi => RegistrarRefusalReason.TldNotSupported,
                CloudflareTransferReason.ExtensionNotSupported => RegistrarRefusalReason.TldNotSupported,
                _ => RegistrarRefusalReason.TransferNotAllowed,
            };

            Assert.Equal(expected, CloudflareOutcomes.TransferReasonOf([reason]));
        }
    }

    /// <summary>A code reason outranks an extension reason, which outranks the rest, whatever the order.</summary>
    [Fact]
    public void TransferReasonOf_MixedReasons_PicksTheMostSpecificKind()
    {
        var mixed = new[]
        {
            CloudflareTransferReason.DomainLocked,
            CloudflareTransferReason.ExtensionNotSupported,
            CloudflareTransferReason.InvalidAuthCode,
        };

        Assert.Equal(RegistrarRefusalReason.EppCodeInvalid, CloudflareOutcomes.TransferReasonOf(mixed));
        Assert.Equal(RegistrarRefusalReason.EppCodeInvalid, CloudflareOutcomes.TransferReasonOf([.. mixed.Reverse()]));
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, CloudflareOutcomes.TransferReasonOf(mixed[..2]));
    }

    /// <summary>A missing domain is not found, a missing sandbox call is not supported, the rest is refused.</summary>
    /// <param name="refusal">The number of the refusal.</param>
    /// <param name="expected">The outcome.</param>
    [Theory]
    [InlineData((int)CloudflareRefusal.NotFound, PanelOperationOutcome.NotFound)]
    [InlineData((int)CloudflareRefusal.NoSandbox, PanelOperationOutcome.NotSupported)]
    [InlineData((int)CloudflareRefusal.AccessDenied, PanelOperationOutcome.Refused)]
    [InlineData((int)CloudflareRefusal.DomainRejected, PanelOperationOutcome.Refused)]
    public void Failures_EveryRefusal_BecomeTheMatchingOutcome(int refusal, PanelOperationOutcome expected)
    {
        var typed = (CloudflareRefusal)refusal;

        Assert.Equal(expected, CloudflareOutcomes.ActionFailure(typed).Outcome);
        Assert.Equal(expected, CloudflareOutcomes.ValueFailure<string>(typed).Outcome);
    }

    /// <summary>An account that is not configured is refused as access denied.</summary>
    [Fact]
    public void Denied_UnconfiguredAccount_IsAnAccessRefusal()
    {
        Assert.Equal(RegistrarRefusalReason.AccessDenied, CloudflareOutcomes.Denied<string>().Reason);
    }

    /// <summary>A value that is not defined is not mapped to a reason by a silent default: it throws.</summary>
    [Fact]
    public void ReasonOf_ValueThatIsNotDefined_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CloudflareOutcomes.ReasonOf((CloudflareRefusal)99));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CloudflareOutcomes.RegistrationReasonOf((CloudflareUnavailableReason)99));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CloudflareOutcomes.TransferReasonOf([(CloudflareTransferReason)99]));
    }
}
