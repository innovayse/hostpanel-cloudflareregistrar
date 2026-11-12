using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the answer of a transfer check into the plugin's type. The answer must hold an entry for the name that was
/// asked about, and the entry must agree with itself: a transferable domain has no reason and a domain that is not
/// transferable has at least one, in the documented words. An answer that does not is not guessed at, it throws.
/// </summary>
internal static class CloudflareTransferCheckReader
{
    /// <summary>Reads the answer of a check.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="domain">The domain that was asked about.</param>
    /// <param name="wire">The result as Cloudflare wrote it.</param>
    /// <returns>What the check says about the domain.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The answer holds no entry for the name, or the entry lacks a member, contradicts itself or holds a word that is
    /// not documented.
    /// </exception>
    public static CloudflareTransferCheck Read(
        string operation,
        CloudflareDomainName domain,
        CloudflareTransferCheckWire wire)
    {
        var entry = (wire.Domains?.Values ?? [])
            .OfType<CloudflareTransferCheckedWire>()
            .FirstOrDefault(candidate => CloudflareDomainName.TryParse(candidate.Name) == domain)
            ?? throw Unexpected(operation, "the answer holds no entry for the name");
        var transferable = entry.Transferable
            ?? throw Unexpected(operation, "the entry does not say whether the domain is transferable");
        var reasons = (entry.Reasons ?? [])
            .Select(reason => CloudflareWords.TransferReasonOf(reason?.Code)
                ?? throw Unexpected(operation, "the entry has a reason that is not documented"))
            .ToList();
        if (transferable != (reasons.Count == 0))
        {
            throw Unexpected(operation, "the entry and its reasons disagree");
        }

        return new CloudflareTransferCheck(reasons);
    }

    /// <summary>Builds the exception for an answer that is not what the documentation describes.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="detail">A fixed phrase that says what was wrong.</param>
    /// <returns>The exception.</returns>
    private static CloudflareUnavailableException Unexpected(string operation, string detail)
    {
        return new CloudflareUnavailableException(operation, CloudflareFailureKind.Unexpected, detail: detail);
    }
}
