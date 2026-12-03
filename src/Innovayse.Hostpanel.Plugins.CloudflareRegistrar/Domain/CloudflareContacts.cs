using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>What the plugin checks about a contact before it is sent.</summary>
internal static class CloudflareContacts
{
    /// <summary>The length of an ISO 3166 alpha-2 country code.</summary>
    private const int CountryCodeLength = 2;

    /// <summary>The character that starts a phone number of the documented form.</summary>
    private const char PhonePrefix = '+';

    /// <summary>The character that separates the country calling code from the number in the documented form.</summary>
    private const char PhoneSeparator = '.';

    /// <summary>The most digits a country calling code has.</summary>
    private const int MaxCallingCodeDigits = 3;

    /// <summary>
    /// Tells whether a contact has every field the documented contact cannot do without. The address needs a street, a
    /// city, a state, a postal code and a country, the contact needs an e-mail address and a phone number, and the
    /// postal information holds the complete name in one string, so a contact without a first or a last name is
    /// refused before anything is sent.
    /// </summary>
    /// <param name="contact">The contact. Personal data: it is read here and never written anywhere.</param>
    /// <returns>
    /// True when the names, the e-mail address, the street, the city, the state and the postal code are filled, the
    /// country is two letters and the phone number has the documented form.
    /// </returns>
    public static bool IsComplete(RegistrarContact contact)
    {
        var country = contact.Country.Trim();
        return country.Length == CountryCodeLength
            && country.All(char.IsAsciiLetter)
            && IsPhone(PhoneOf(contact))
            && !string.IsNullOrWhiteSpace(contact.FirstName)
            && !string.IsNullOrWhiteSpace(contact.LastName)
            && !string.IsNullOrWhiteSpace(contact.Email)
            && !string.IsNullOrWhiteSpace(contact.Address1)
            && !string.IsNullOrWhiteSpace(contact.City)
            && !string.IsNullOrWhiteSpace(contact.State)
            && !string.IsNullOrWhiteSpace(contact.PostalCode);
    }

    /// <summary>
    /// Reads the phone number to send. The structured number of SDK 3.19.0 is written in the form of RFC 5733
    /// (<c>+{country code}.{number}</c>), which is the documented form, so it needs no guessing; a host that does not
    /// send it (an older one, or a number it could not parse) leaves the free text number, which is checked as before.
    /// </summary>
    /// <param name="contact">The contact. Personal data: it is read here and never written anywhere.</param>
    /// <returns>The trimmed phone number, which may still fail <see cref="IsComplete"/>.</returns>
    public static string PhoneOf(RegistrarContact contact)
    {
        return contact.PhoneNumber is { } structured ? structured.ToEpp() : contact.Phone.Trim();
    }

    /// <summary>Tells whether a phone number has the form the documentation asks for.</summary>
    /// <param name="phone">The trimmed phone number.</param>
    /// <returns>
    /// True for <c>+{country code}.{number}</c>: a plus sign, one to three digits, a dot and digits, with no space or
    /// dash.
    /// </returns>
    private static bool IsPhone(string phone)
    {
        if (phone.Length == 0 || phone[0] != PhonePrefix)
        {
            return false;
        }

        var parts = phone[1..].Split(PhoneSeparator);
        return parts.Length == 2
            && parts[0].Length is >= 1 and <= MaxCallingCodeDigits
            && parts[0].All(char.IsAsciiDigit)
            && parts[1].Length > 0
            && parts[1].All(char.IsAsciiDigit);
    }
}
