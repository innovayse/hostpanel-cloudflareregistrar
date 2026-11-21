using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Application;

/// <summary>
/// The one place a refusal of Cloudflare becomes an outcome of the SDK, so every operation answers the same way, and
/// the one place the reasons of a domain check and of a transfer check become a refusal reason of the SDK.
/// </summary>
internal static class CloudflareOutcomes
{
    /// <summary>Gets the SDK's refusal reason for a refusal.</summary>
    /// <param name="refusal">The refusal.</param>
    /// <returns>
    /// Access denied for a rejected token, top level domain not supported for a name the domain check rejected. A
    /// missing domain is not a refusal and a missing sandbox call is not supported; both are answered before this is
    /// asked, so they map to the generic reason only as a last resort.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="refusal"/> is not a defined value.</exception>
    public static RegistrarRefusalReason ReasonOf(CloudflareRefusal refusal)
    {
        return refusal switch
        {
            CloudflareRefusal.AccessDenied => RegistrarRefusalReason.AccessDenied,
            CloudflareRefusal.NotFound => RegistrarRefusalReason.Other,
            CloudflareRefusal.NoSandbox => RegistrarRefusalReason.Other,
            CloudflareRefusal.DomainRejected => RegistrarRefusalReason.TldNotSupported,
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Not a Cloudflare refusal."),
        };
    }

    /// <summary>Gets the SDK's refusal reason for a name that a domain check says cannot be registered.</summary>
    /// <param name="reason">The reason the check gave.</param>
    /// <returns>
    /// Domain unavailable for a taken name and for a premium one, which the API does not register; top level domain not
    /// supported for an extension that is not sold through the API.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="reason"/> is not a defined value.</exception>
    public static RegistrarRefusalReason RegistrationReasonOf(CloudflareUnavailableReason reason)
    {
        return reason switch
        {
            CloudflareUnavailableReason.DomainUnavailable => RegistrarRefusalReason.DomainUnavailable,
            CloudflareUnavailableReason.DomainPremium => RegistrarRefusalReason.DomainUnavailable,
            CloudflareUnavailableReason.ExtensionNotSupportedViaApi => RegistrarRefusalReason.TldNotSupported,
            CloudflareUnavailableReason.ExtensionNotSupported => RegistrarRefusalReason.TldNotSupported,
            CloudflareUnavailableReason.ExtensionDisallowsRegistration => RegistrarRefusalReason.TldNotSupported,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not a Cloudflare reason."),
        };
    }

    /// <summary>Gets the SDK's availability reason for a name that a domain check says cannot be registered.</summary>
    /// <param name="reason">
    /// The reason the check gave, one that is answered as a value: <c>DomainUnavailable</c> or <c>DomainPremium</c>.
    /// </param>
    /// <returns>Registered for a taken name, premium for a premium one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="reason"/> is a reason that is refused instead of answered, or not a defined value.
    /// </exception>
    public static RegistrarAvailabilityReason AvailabilityReasonOf(CloudflareUnavailableReason reason)
    {
        return reason switch
        {
            CloudflareUnavailableReason.DomainUnavailable => RegistrarAvailabilityReason.Registered,
            CloudflareUnavailableReason.DomainPremium => RegistrarAvailabilityReason.Premium,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not a reason answered as a value."),
        };
    }

    /// <summary>Gets the SDK's refusal reason for a domain that a transfer check says cannot move in.</summary>
    /// <param name="reasons">The reasons the check gave; at least one.</param>
    /// <returns>
    /// Authorization code invalid when a reason names the code, otherwise top level domain not supported when a reason
    /// names the extension, otherwise transfer not allowed.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A reason is not a defined value.</exception>
    public static RegistrarRefusalReason TransferReasonOf(IReadOnlyList<CloudflareTransferReason> reasons)
    {
        var kinds = reasons.Select(TransferKindOf).ToList();
        if (kinds.Contains(RegistrarRefusalReason.EppCodeInvalid))
        {
            return RegistrarRefusalReason.EppCodeInvalid;
        }

        return kinds.Contains(RegistrarRefusalReason.TldNotSupported)
            ? RegistrarRefusalReason.TldNotSupported
            : RegistrarRefusalReason.TransferNotAllowed;
    }

    /// <summary>Answers a value operation with what Cloudflare refused.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="refusal">The refusal.</param>
    /// <returns>A refusal.</returns>
    public static ValueResult<T, RegistrarRefusalReason> Refused<T>(CloudflareRefusal refusal)
        where T : class
    {
        return ValueResult<T, RegistrarRefusalReason>.Refused(ReasonOf(refusal));
    }

    /// <summary>Answers a value operation with what Cloudflare refused, or did not hold, or does not have.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <param name="refusal">The refusal.</param>
    /// <returns>
    /// Not found for a domain the account does not hold, not supported for a call the sandbox lacks, otherwise a
    /// refusal.
    /// </returns>
    public static ValueResult<T, RegistrarRefusalReason> ValueFailure<T>(CloudflareRefusal refusal)
        where T : class
    {
        return refusal switch
        {
            CloudflareRefusal.NotFound => ValueResult<T, RegistrarRefusalReason>.NotFound(),
            CloudflareRefusal.NoSandbox => ValueResult<T, RegistrarRefusalReason>.NotSupported(),
            _ => Refused<T>(refusal),
        };
    }

    /// <summary>Answers a change with what Cloudflare refused, or did not hold, or does not have.</summary>
    /// <param name="refusal">The refusal.</param>
    /// <returns>
    /// Not found for a domain the account does not hold, not supported for a call the sandbox lacks, otherwise a
    /// refusal.
    /// </returns>
    public static OperationResult<RegistrarRefusalReason> ActionFailure(CloudflareRefusal refusal)
    {
        return refusal switch
        {
            CloudflareRefusal.NotFound => OperationResult<RegistrarRefusalReason>.NotFound(),
            CloudflareRefusal.NoSandbox => OperationResult<RegistrarRefusalReason>.NotSupported(),
            _ => OperationResult<RegistrarRefusalReason>.Refused(ReasonOf(refusal)),
        };
    }

    /// <summary>Answers a value operation of an account that is not configured.</summary>
    /// <typeparam name="T">The value the operation answers.</typeparam>
    /// <returns>A refusal for access.</returns>
    public static ValueResult<T, RegistrarRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>Sorts one reason of a transfer check into the refusal reason it points at.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>Authorization code invalid, top level domain not supported, or transfer not allowed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="reason"/> is not a defined value.</exception>
    private static RegistrarRefusalReason TransferKindOf(CloudflareTransferReason reason)
    {
        return reason switch
        {
            CloudflareTransferReason.InvalidAuthCode => RegistrarRefusalReason.EppCodeInvalid,
            CloudflareTransferReason.InvalidAuthCodeFormat => RegistrarRefusalReason.EppCodeInvalid,
            CloudflareTransferReason.ExtensionNotSupportedViaApi => RegistrarRefusalReason.TldNotSupported,
            CloudflareTransferReason.ExtensionNotSupported => RegistrarRefusalReason.TldNotSupported,
            CloudflareTransferReason.DomainPremium => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.ExtensionDisallowsTransfer => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainNotExists => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainOnCloudflare => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainLocked => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.RegistryStatus => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainOutsideTransferWindow => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainMaxTerm => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DnssecEnabled => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.ZoneNotFound => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.ZoneStatusInvalid => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.InvalidZonePlan => RegistrarRefusalReason.TransferNotAllowed,
            CloudflareTransferReason.DomainUnsupported => RegistrarRefusalReason.TransferNotAllowed,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not a Cloudflare reason."),
        };
    }
}
