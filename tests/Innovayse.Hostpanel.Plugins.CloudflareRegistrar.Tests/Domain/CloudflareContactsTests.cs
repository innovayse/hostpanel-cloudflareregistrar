using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>
/// A contact is checked for the fields Cloudflare cannot register without.
/// </summary>
public sealed class CloudflareContactsTests
{
    /// <summary>A contact with every required field is complete.</summary>
    [Fact]
    public void IsComplete_FullContact_IsTrue()
    {
        Assert.True(CloudflareContacts.IsComplete(FakeContacts.Host()));
    }

    /// <summary>
    /// A contact missing a required field, or with a country that is not two letters, is not complete.
    /// </summary>
    [Fact]
    public void IsComplete_MissingFieldOrBadCountry_IsFalse()
    {
        var contact = FakeContacts.Host();

        Assert.False(CloudflareContacts.IsComplete(contact with { FirstName = " " }));
        Assert.False(CloudflareContacts.IsComplete(contact with { LastName = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { Email = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { Phone = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { Address1 = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { City = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { State = string.Empty }));
        Assert.False(CloudflareContacts.IsComplete(contact with { PostalCode = " " }));
        Assert.False(CloudflareContacts.IsComplete(contact with { Country = "USA" }));
        Assert.False(CloudflareContacts.IsComplete(contact with { Country = "U1" }));
    }

    /// <summary>
    /// The state and the postal code are required, because the documented address of Cloudflare requires them; the
    /// optional organization and second street line are not.
    /// </summary>
    [Fact]
    public void IsComplete_WithoutOrganizationAndSecondLine_IsStillTrue()
    {
        var contact = FakeContacts.Host() with { Organization = null, Address2 = null };

        Assert.True(CloudflareContacts.IsComplete(contact));
    }

    /// <summary>A phone number needs the documented form: a plus sign, the calling code, a dot and digits.</summary>
    /// <param name="phone">The phone number.</param>
    /// <param name="expected">Whether the contact is complete with it.</param>
    [Theory]
    [InlineData("+1.5550100", true)]
    [InlineData(" +374.55123456 ", true)]
    [InlineData("+1 5550100", false)]
    [InlineData("+15550100", false)]
    [InlineData("1.5550100", false)]
    [InlineData("+1234.5550100", false)]
    [InlineData("+1.555-0100", false)]
    [InlineData("+1.", false)]
    [InlineData("+.5550100", false)]
    [InlineData("+1.5.5", false)]
    public void IsComplete_Phone_NeedsTheDocumentedForm(string phone, bool expected)
    {
        Assert.Equal(expected, CloudflareContacts.IsComplete(FakeContacts.Host() with { Phone = phone }));
    }

    /// <summary>
    /// The structured phone number of the host is sent in the documented form and wins over the free text, so a
    /// number the free text spells with spaces is still accepted.
    /// </summary>
    [Fact]
    public void PhoneOf_StructuredNumber_IsTheDocumentedFormAndWinsOverTheFreeText()
    {
        var contact = FakeContacts.Host() with
        {
            Phone = "+374 10 123456",
            PhoneNumber = RegistrarPhone.Create(374, "10123456"),
        };

        Assert.Equal("+374.10123456", CloudflareContacts.PhoneOf(contact));
        Assert.True(CloudflareContacts.IsComplete(contact));
    }

    /// <summary>Without a structured number the trimmed free text is read, as an older host sends it.</summary>
    [Fact]
    public void PhoneOf_NoStructuredNumber_IsTheTrimmedFreeText()
    {
        var contact = FakeContacts.Host() with { Phone = " +1.5550100 ", PhoneNumber = null };

        Assert.Equal("+1.5550100", CloudflareContacts.PhoneOf(contact));
    }
}
