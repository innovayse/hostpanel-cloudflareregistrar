using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>Contacts for the tests, in the form of the host. All data is made up.</summary>
internal static class FakeContacts
{
    /// <summary>Builds a contact of the host.</summary>
    /// <param name="first">The first name.</param>
    /// <param name="last">The last name.</param>
    /// <param name="email">The e-mail address.</param>
    /// <returns>A complete contact.</returns>
    public static RegistrarContact Host(
        string first = "Jane",
        string last = "Doe",
        string email = "jane.doe@example.test")
    {
        return new RegistrarContact(
            first,
            last,
            "Example Trading",
            email,
            "+1.5550100",
            "1 Example Street",
            "Suite 2",
            "Example City",
            "Example State",
            "12345",
            "US");
    }
}
