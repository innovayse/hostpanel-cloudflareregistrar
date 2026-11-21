using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The words Cloudflare uses for a status, a workflow state, a privacy mode, a tier and a reason, each matched by exact
/// name against an explicit table. Nothing is parsed into an enum, because a parser would also accept numbers and
/// comma lists, and a word that is not in a table is not guessed at: the table says it is unknown, and the caller
/// throws.
/// </summary>
internal static class CloudflareWords
{
    /// <summary>The tier word of an ordinary price.</summary>
    public const string StandardTier = "standard";

    /// <summary>The tier word of a premium price.</summary>
    public const string PremiumTier = "premium";

    /// <summary>The statuses of the DNSSEC of a zone, as the documentation lists them.</summary>
    private static readonly Dictionary<string, CloudflareDnssecStatus> DnssecStatuses = new(StringComparer.Ordinal)
    {
        ["active"] = CloudflareDnssecStatus.Active,
        ["pending"] = CloudflareDnssecStatus.Pending,
        ["disabled"] = CloudflareDnssecStatus.Disabled,
        ["pending-disabled"] = CloudflareDnssecStatus.PendingDisabled,
        ["error"] = CloudflareDnssecStatus.Error,
    };

    /// <summary>The statuses of a registration, as the documentation lists them.</summary>
    private static readonly Dictionary<string, CloudflareDomainStatus> Statuses = new(StringComparer.Ordinal)
    {
        ["active"] = CloudflareDomainStatus.Active,
        ["registration_pending"] = CloudflareDomainStatus.RegistrationPending,
        ["transfer_pending"] = CloudflareDomainStatus.TransferPending,
        ["expired"] = CloudflareDomainStatus.Expired,
        ["suspended"] = CloudflareDomainStatus.Suspended,
        ["redemption_period"] = CloudflareDomainStatus.RedemptionPeriod,
        ["pending_delete"] = CloudflareDomainStatus.PendingDelete,
    };

    /// <summary>The states of a workflow, as the documentation lists them.</summary>
    private static readonly Dictionary<string, CloudflareWorkflowState> States = new(StringComparer.Ordinal)
    {
        ["pending"] = CloudflareWorkflowState.Pending,
        ["in_progress"] = CloudflareWorkflowState.InProgress,
        ["action_required"] = CloudflareWorkflowState.ActionRequired,
        ["blocked"] = CloudflareWorkflowState.Blocked,
        ["succeeded"] = CloudflareWorkflowState.Succeeded,
        ["failed"] = CloudflareWorkflowState.Failed,
    };

    /// <summary>The privacy modes, as the documentation lists them.</summary>
    private static readonly Dictionary<string, CloudflarePrivacyMode> PrivacyModes = new(StringComparer.Ordinal)
    {
        ["off"] = CloudflarePrivacyMode.Off,
        ["redaction"] = CloudflarePrivacyMode.Redaction,
    };

    /// <summary>The reasons a domain check gives for a name that cannot be registered.</summary>
    private static readonly Dictionary<string, CloudflareUnavailableReason> Reasons = new(StringComparer.Ordinal)
    {
        ["domain_unavailable"] = CloudflareUnavailableReason.DomainUnavailable,
        ["domain_premium"] = CloudflareUnavailableReason.DomainPremium,
        ["extension_not_supported_via_api"] = CloudflareUnavailableReason.ExtensionNotSupportedViaApi,
        ["extension_not_supported"] = CloudflareUnavailableReason.ExtensionNotSupported,
        ["extension_disallows_registration"] = CloudflareUnavailableReason.ExtensionDisallowsRegistration,
    };

    /// <summary>The reasons a transfer check gives for a domain that cannot be transferred in.</summary>
    private static readonly Dictionary<string, CloudflareTransferReason> TransferReasons = new(StringComparer.Ordinal)
    {
        ["extension_not_supported_via_api"] = CloudflareTransferReason.ExtensionNotSupportedViaApi,
        ["extension_not_supported"] = CloudflareTransferReason.ExtensionNotSupported,
        ["domain_premium"] = CloudflareTransferReason.DomainPremium,
        ["extension_disallows_transfer"] = CloudflareTransferReason.ExtensionDisallowsTransfer,
        ["domain_not_exists"] = CloudflareTransferReason.DomainNotExists,
        ["domain_on_cloudflare"] = CloudflareTransferReason.DomainOnCloudflare,
        ["domain_locked"] = CloudflareTransferReason.DomainLocked,
        ["registry_status"] = CloudflareTransferReason.RegistryStatus,
        ["domain_outside_transfer_window"] = CloudflareTransferReason.DomainOutsideTransferWindow,
        ["domain_max_term"] = CloudflareTransferReason.DomainMaxTerm,
        ["invalid_auth_code"] = CloudflareTransferReason.InvalidAuthCode,
        ["invalid_auth_code_format"] = CloudflareTransferReason.InvalidAuthCodeFormat,
        ["dnssec_enabled"] = CloudflareTransferReason.DnssecEnabled,
        ["zone_not_found"] = CloudflareTransferReason.ZoneNotFound,
        ["zone_status_invalid"] = CloudflareTransferReason.ZoneStatusInvalid,
        ["invalid_zone_plan"] = CloudflareTransferReason.InvalidZonePlan,
        ["domain_unsupported"] = CloudflareTransferReason.DomainUnsupported,
    };

    /// <summary>Reads the status word of a registration.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The status, or null when the word is not one of the documented list.</returns>
    public static CloudflareDomainStatus? StatusOf(string? word)
    {
        return Lookup(Statuses, word);
    }

    /// <summary>Reads the state word of a workflow.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The state, or null when the word is not one of the documented list.</returns>
    public static CloudflareWorkflowState? StateOf(string? word)
    {
        return Lookup(States, word);
    }

    /// <summary>Reads the privacy mode word of a registration.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The mode, or null when the word is not one of the documented list.</returns>
    public static CloudflarePrivacyMode? PrivacyModeOf(string? word)
    {
        return Lookup(PrivacyModes, word);
    }

    /// <summary>Reads the reason word of a domain check.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The reason, or null when the word is not one of the documented list.</returns>
    public static CloudflareUnavailableReason? ReasonOf(string? word)
    {
        return Lookup(Reasons, word);
    }

    /// <summary>Reads the reason word of a transfer check.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The reason, or null when the word is not one of the documented list.</returns>
    public static CloudflareTransferReason? TransferReasonOf(string? word)
    {
        return Lookup(TransferReasons, word);
    }

    /// <summary>Reads the status word of the DNSSEC of a zone.</summary>
    /// <param name="word">The word Cloudflare sent, or null.</param>
    /// <returns>The status, or null when the word is not one of the documented list.</returns>
    public static CloudflareDnssecStatus? DnssecStatusOf(string? word)
    {
        return Lookup(DnssecStatuses, word);
    }

    /// <summary>Gets the word that asks Cloudflare to put the DNSSEC of a zone in a status.</summary>
    /// <param name="status">The status.</param>
    /// <returns>The word the documentation names for it.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is not a defined value.</exception>
    public static string WordOf(CloudflareDnssecStatus status)
    {
        return WordIn(DnssecStatuses, status)
            ?? throw new ArgumentOutOfRangeException(nameof(status), status, "Not a DNSSEC status.");
    }

    /// <summary>Gets the word that asks Cloudflare for a privacy mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The word the documentation names for it.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined value.</exception>
    public static string WordOf(CloudflarePrivacyMode mode)
    {
        return WordIn(PrivacyModes, mode)
            ?? throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not a privacy mode.");
    }

    /// <summary>Finds the word a table holds for a value, so one table serves the reading and the writing.</summary>
    /// <typeparam name="T">The value the table maps to.</typeparam>
    /// <param name="table">The table.</param>
    /// <param name="value">The value.</param>
    /// <returns>The word, or null when the table holds no word for the value.</returns>
    private static string? WordIn<T>(Dictionary<string, T> table, T value)
        where T : struct, Enum
    {
        foreach (var (word, known) in table)
        {
            if (EqualityComparer<T>.Default.Equals(known, value))
            {
                return word;
            }
        }

        return null;
    }

    /// <summary>Looks a word up in a table.</summary>
    /// <typeparam name="T">The value the table maps to.</typeparam>
    /// <param name="table">The table.</param>
    /// <param name="word">The word, or null.</param>
    /// <returns>The value, or null when the table does not hold the word.</returns>
    private static T? Lookup<T>(Dictionary<string, T> table, string? word)
        where T : struct
    {
        return word is not null && table.TryGetValue(word, out var value) ? value : null;
    }
}
