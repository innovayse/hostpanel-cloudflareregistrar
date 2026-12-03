using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// The one place that turns the contact of the contract into the contacts of a registration or a transfer. The
/// contract holds one contact, and Cloudflare asks the caller for the registrant only, so it is sent in that role.
/// </summary>
internal static class CloudflareContactMapper
{
    /// <summary>Builds the contacts of a request.</summary>
    /// <param name="contact">
    /// The contact, accepted by <see cref="CloudflareContacts.IsComplete"/>. Personal data: it is read here and
    /// never written anywhere but into the body.
    /// </param>
    /// <returns>The contacts, holding the registrant.</returns>
    public static CloudflareContactsWire ToWire(RegistrarContact contact)
    {
        var street = string.IsNullOrWhiteSpace(contact.Address2)
            ? contact.Address1.Trim()
            : contact.Address1.Trim() + ", " + contact.Address2.Trim();
        var organization = string.IsNullOrWhiteSpace(contact.Organization) ? null : contact.Organization.Trim();
        var address = new CloudflareAddressWire(
            street,
            contact.City.Trim(),
            contact.State.Trim(),
            contact.PostalCode.Trim(),
            contact.Country.Trim().ToUpperInvariant());
        var name = contact.FirstName.Trim() + " " + contact.LastName.Trim();
        var postal = new CloudflarePostalInfoWire(name, organization, address);
        return new CloudflareContactsWire(
            new CloudflareContactWire(contact.Email.Trim(), CloudflareContacts.PhoneOf(contact), postal));
    }
}
