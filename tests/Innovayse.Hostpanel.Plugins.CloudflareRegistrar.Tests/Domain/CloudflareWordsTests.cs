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
    public static TheoryData<string, int> DocumentedStatuses => new()
    {
        { "active", (int)CloudflareDomainStatus.Active },
        { "registration_pending", (int)CloudflareDomainStatus.RegistrationPending },
        { "transfer_pending", (int)CloudflareDomainStatus.TransferPending },
        { "expired", (int)CloudflareDomainStatus.Expired },
        { "suspended", (int)CloudflareDomainStatus.Suspended },
        { "redemption_period", (int)CloudflareDomainStatus.RedemptionPeriod },
        { "pending_delete", (int)CloudflareDomainStatus.PendingDelete },
    };

    /// <summary>The states of a workflow, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, int> DocumentedStates => new()
    {
        { "pending", (int)CloudflareWorkflowState.Pending },
        { "in_progress", (int)CloudflareWorkflowState.InProgress },
        { "action_required", (int)CloudflareWorkflowState.ActionRequired },
        { "blocked", (int)CloudflareWorkflowState.Blocked },
        { "succeeded", (int)CloudflareWorkflowState.Succeeded },
        { "failed", (int)CloudflareWorkflowState.Failed },
    };

    /// <summary>The reasons of a domain check, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, int> DocumentedReasons => new()
    {
        { "domain_unavailable", (int)CloudflareUnavailableReason.DomainUnavailable },
        { "domain_premium", (int)CloudflareUnavailableReason.DomainPremium },
        { "extension_not_supported_via_api", (int)CloudflareUnavailableReason.ExtensionNotSupportedViaApi },
        { "extension_not_supported", (int)CloudflareUnavailableReason.ExtensionNotSupported },
        { "extension_disallows_registration", (int)CloudflareUnavailableReason.ExtensionDisallowsRegistration },
    };

    /// <summary>The reasons of a transfer check, as the OpenAPI schema lists them, with the value of each.</summary>
    public static TheoryData<string, int> DocumentedTransferReasons => new()
    {
        { "extension_not_supported_via_api", (int)CloudflareTransferReason.ExtensionNotSupportedViaApi },
        { "extension_not_supported", (int)CloudflareTransferReason.ExtensionNotSupported },
        { "domain_premium", (int)CloudflareTransferReason.DomainPremium },
        { "extension_disallows_transfer", (int)CloudflareTransferReason.ExtensionDisallowsTransfer },
        { "domain_not_exists", (int)CloudflareTransferReason.DomainNotExists },
        { "domain_on_cloudflare", (int)CloudflareTransferReason.DomainOnCloudflare },
        { "domain_locked", (int)CloudflareTransferReason.DomainLocked },
        { "registry_status", (int)CloudflareTransferReason.RegistryStatus },
        { "domain_outside_transfer_window", (int)CloudflareTransferReason.DomainOutsideTransferWindow },
        { "domain_max_term", (int)CloudflareTransferReason.DomainMaxTerm },
        { "invalid_auth_code", (int)CloudflareTransferReason.InvalidAuthCode },
        { "invalid_auth_code_format", (int)CloudflareTransferReason.InvalidAuthCodeFormat },
        { "dnssec_enabled", (int)CloudflareTransferReason.DnssecEnabled },
        { "zone_not_found", (int)CloudflareTransferReason.ZoneNotFound },
        { "zone_status_invalid", (int)CloudflareTransferReason.ZoneStatusInvalid },
        { "invalid_zone_plan", (int)CloudflareTransferReason.InvalidZonePlan },
        { "domain_unsupported", (int)CloudflareTransferReason.DomainUnsupported },
    };

    /// <summary>Every documented status word reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The number of the value.</param>
    [Theory]
    [MemberData(nameof(DocumentedStatuses))]
    public void StatusOf_DocumentedWord_ReadsAsItsValue(string word, int expected)
    {
        Assert.Equal((CloudflareDomainStatus)expected, CloudflareWords.StatusOf(word));
    }

    /// <summary>Every documented workflow state reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The number of the value.</param>
    [Theory]
    [MemberData(nameof(DocumentedStates))]
    public void StateOf_DocumentedWord_ReadsAsItsValue(string word, int expected)
    {
        Assert.Equal((CloudflareWorkflowState)expected, CloudflareWords.StateOf(word));
    }

    /// <summary>Every documented reason of a domain check reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The number of the value.</param>
    [Theory]
    [MemberData(nameof(DocumentedReasons))]
    public void ReasonOf_DocumentedWord_ReadsAsItsValue(string word, int expected)
    {
        Assert.Equal((CloudflareUnavailableReason)expected, CloudflareWords.ReasonOf(word));
    }

    /// <summary>Every documented reason of a transfer check reads as its value.</summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The number of the value.</param>
    [Theory]
    [MemberData(nameof(DocumentedTransferReasons))]
    public void TransferReasonOf_DocumentedWord_ReadsAsItsValue(string word, int expected)
    {
        Assert.Equal((CloudflareTransferReason)expected, CloudflareWords.TransferReasonOf(word));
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
        var statuses = DocumentedStatuses.Select(row => (CloudflareDomainStatus)(int)row[1]).Order();
        var states = DocumentedStates.Select(row => (CloudflareWorkflowState)(int)row[1]).Order();
        var reasons = DocumentedReasons.Select(row => (CloudflareUnavailableReason)(int)row[1]).Order();
        var transfer = DocumentedTransferReasons.Select(row => (CloudflareTransferReason)(int)row[1]).Order();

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
        Assert.Null(CloudflareWords.DnssecStatusOf(word));
    }

    /// <summary>Every DNSSEC status word is read as its status, and written back as the same word.</summary>
    /// <param name="word">The word.</param>
    /// <param name="status">The number of the status.</param>
    [Theory]
    [InlineData("active", (int)CloudflareDnssecStatus.Active)]
    [InlineData("pending", (int)CloudflareDnssecStatus.Pending)]
    [InlineData("disabled", (int)CloudflareDnssecStatus.Disabled)]
    [InlineData("pending-disabled", (int)CloudflareDnssecStatus.PendingDisabled)]
    [InlineData("error", (int)CloudflareDnssecStatus.Error)]
    public void DnssecStatuses_RoundTrip(string word, int status)
    {
        Assert.Equal((CloudflareDnssecStatus)status, CloudflareWords.DnssecStatusOf(word));
        Assert.Equal(word, CloudflareWords.WordOf((CloudflareDnssecStatus)status));
    }

    /// <summary>A value that is not a DNSSEC status has no word.</summary>
    [Fact]
    public void WordOf_UndefinedDnssecStatus_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CloudflareWords.WordOf((CloudflareDnssecStatus)99));
    }
}
