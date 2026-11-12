using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>
/// The words of Cloudflare are read from explicit tables written from the documented lists: every documented word has
/// its value, every value has a word, and a word that is not on the list is unknown, never guessed.
/// </summary>
public sealed class CloudflareWordsTests
{
    /// <summary>The statuses of a registration, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, CloudflareDomainStatus> DocumentedStatuses => new()
    {
        { "active", CloudflareDomainStatus.Active },
        { "registration_pending", CloudflareDomainStatus.RegistrationPending },
        { "transfer_pending", CloudflareDomainStatus.TransferPending },
        { "expired", CloudflareDomainStatus.Expired },
        { "suspended", CloudflareDomainStatus.Suspended },
        { "redemption_period", CloudflareDomainStatus.RedemptionPeriod },
        { "pending_delete", CloudflareDomainStatus.PendingDelete },
    };

    /// <summary>The states of a workflow, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, CloudflareWorkflowState> DocumentedStates => new()
    {
        { "pending", CloudflareWorkflowState.Pending },
        { "in_progress", CloudflareWorkflowState.InProgress },
        { "action_required", CloudflareWorkflowState.ActionRequired },
        { "blocked", CloudflareWorkflowState.Blocked },
        { "succeeded", CloudflareWorkflowState.Succeeded },
        { "failed", CloudflareWorkflowState.Failed },
    };

    /// <summary>The reasons of a domain check, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, CloudflareUnavailableReason> DocumentedReasons => new()
    {
        { "domain_unavailable", CloudflareUnavailableReason.DomainUnavailable },
        { "domain_premium", CloudflareUnavailableReason.DomainPremium },
        { "extension_not_supported_via_api", CloudflareUnavailableReason.ExtensionNotSupportedViaApi },
        { "extension_not_supported", CloudflareUnavailableReason.ExtensionNotSupported },
        { "extension_disallows_registration", CloudflareUnavailableReason.ExtensionDisallowsRegistration },
    };

    /// <summary>The reasons of a transfer check, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, CloudflareTransferReason> DocumentedTransferReasons => new()
    {
        { "extension_not_supported_via_api", CloudflareTransferReason.ExtensionNotSupportedViaApi },
        { "extension_not_supported", CloudflareTransferReason.ExtensionNotSupported },
        { "domain_premium", CloudflareTransferReason.DomainPremium },
        { "extension_disallows_transfer", CloudflareTransferReason.ExtensionDisallowsTransfer },
        { "domain_not_exists", CloudflareTransferReason.DomainNotExists },
        { "domain_on_cloudflare", CloudflareTransferReason.DomainOnCloudflare },
        { "domain_locked", CloudflareTransferReason.DomainLocked },
        { "registry_status", CloudflareTransferReason.RegistryStatus },
        { "domain_outside_transfer_window", CloudflareTransferReason.DomainOutsideTransferWindow },
        { "domain_max_term", CloudflareTransferReason.DomainMaxTerm },
        { "invalid_auth_code", CloudflareTransferReason.InvalidAuthCode },
        { "invalid_auth_code_format", CloudflareTransferReason.InvalidAuthCodeFormat },
        { "dnssec_enabled", CloudflareTransferReason.DnssecEnabled },
        { "zone_not_found", CloudflareTransferReason.ZoneNotFound },
        { "zone_status_invalid", CloudflareTransferReason.ZoneStatusInvalid },
        { "invalid_zone_plan", CloudflareTransferReason.InvalidZonePlan },
        { "domain_unsupported", CloudflareTransferReason.DomainUnsupported },
    };

    /// <summary>Every documented status word reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [MemberData(nameof(DocumentedStatuses))]
    public void StatusOf_DocumentedWord_ReadsAsItsValue(string word, CloudflareDomainStatus expected)
    {
        Assert.Equal(expected, CloudflareWords.StatusOf(word));
    }

    /// <summary>Every documented workflow state reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [MemberData(nameof(DocumentedStates))]
    public void StateOf_DocumentedWord_ReadsAsItsValue(string word, CloudflareWorkflowState expected)
    {
        Assert.Equal(expected, CloudflareWords.StateOf(word));
    }

    /// <summary>Every documented reason of a domain check reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [MemberData(nameof(DocumentedReasons))]
    public void ReasonOf_DocumentedWord_ReadsAsItsValue(string word, CloudflareUnavailableReason expected)
    {
        Assert.Equal(expected, CloudflareWords.ReasonOf(word));
    }

    /// <summary>Every documented reason of a transfer check reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [MemberData(nameof(DocumentedTransferReasons))]
    public void TransferReasonOf_DocumentedWord_ReadsAsItsValue(string word, CloudflareTransferReason expected)
    {
        Assert.Equal(expected, CloudflareWords.TransferReasonOf(word));
    }

    /// <summary>The two privacy words read as their values and write back as the same words.</summary>
    [Fact]
    public void PrivacyMode_Words_RoundTrip()
    {
        Assert.Equal(CloudflarePrivacyMode.Off, CloudflareWords.PrivacyModeOf("off"));
        Assert.Equal(CloudflarePrivacyMode.Redaction, CloudflareWords.PrivacyModeOf("redaction"));
        Assert.Equal("off", CloudflareWords.WordOf(CloudflarePrivacyMode.Off));
        Assert.Equal("redaction", CloudflareWords.WordOf(CloudflarePrivacyMode.Redaction));
    }

    /// <summary>
    /// Every value of every enum has a word in its table, so a value added to an enum without a word is caught here.
    /// </summary>
    [Fact]
    public void Tables_HoldAWordForEveryValue()
    {
        var statuses = DocumentedStatuses.Select(row => (CloudflareDomainStatus)row[1]).Order();
        var states = DocumentedStates.Select(row => (CloudflareWorkflowState)row[1]).Order();
        var reasons = DocumentedReasons.Select(row => (CloudflareUnavailableReason)row[1]).Order();
        var transfer = DocumentedTransferReasons.Select(row => (CloudflareTransferReason)row[1]).Order();

        Assert.Equal(Enum.GetValues<CloudflareDomainStatus>().Order(), statuses);
        Assert.Equal(Enum.GetValues<CloudflareWorkflowState>().Order(), states);
        Assert.Equal(Enum.GetValues<CloudflareUnavailableReason>().Order(), reasons);
        Assert.Equal(Enum.GetValues<CloudflareTransferReason>().Order(), transfer);
    }

    /// <summary>
    /// A word that is not on a list, in another case, with white space, a number or a comma list, is unknown: the
    /// tables are exact and nothing is parsed.
    /// </summary>
    /// <param name="word">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Active")]
    [InlineData("ACTIVE")]
    [InlineData(" active")]
    [InlineData("active ")]
    [InlineData("1")]
    [InlineData("active,expired")]
    [InlineData("succeed")]
    [InlineData("registrar_lock")]
    public void Words_UnknownText_IsUnknownInEveryTable(string? word)
    {
        Assert.Null(CloudflareWords.StatusOf(word));
        Assert.Null(CloudflareWords.StateOf(word));
        Assert.Null(CloudflareWords.ReasonOf(word));
        Assert.Null(CloudflareWords.TransferReasonOf(word));
        Assert.Null(CloudflareWords.PrivacyModeOf(word));
    }
}
