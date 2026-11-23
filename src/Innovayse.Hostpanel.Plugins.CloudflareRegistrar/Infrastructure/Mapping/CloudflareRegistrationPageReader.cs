using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns a page of the registrations of the account into the plugin's type, reading every registration with the same
/// rules as the read of one registration, so the mapping is written once.
/// </summary>
internal static class CloudflareRegistrationPageReader
{
    /// <summary>Reads a page.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="page">The page as Cloudflare wrote it.</param>
    /// <returns>The registrations, and the cursor of the next page unless this is the last one.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// The page holds no result, or an element is the JSON null, or a registration is not in the documented shape.
    /// </exception>
    public static CloudflareRegistrationPage Read(string operation, CloudflarePageWire<CloudflareRegistrationWire> page)
    {
        var elements = page.Result
            ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer holds no result");
        var registrations = elements
            .Select(element => element
                ?? throw CloudflareUnavailableException.Unexpected(operation, "the answer has an empty element"))
            .Select(element => CloudflareDomainReader.Read(
                operation,
                CloudflareDomainName.TryParse(element.DomainName)
                    ?? throw CloudflareUnavailableException.Unexpected(operation, "a registration has no usable name"),
                element))
            .ToList();
        var cursor = page.ResultInfo?.Cursor;
        return new CloudflareRegistrationPage(registrations, string.IsNullOrEmpty(cursor) ? null : cursor);
    }
}
