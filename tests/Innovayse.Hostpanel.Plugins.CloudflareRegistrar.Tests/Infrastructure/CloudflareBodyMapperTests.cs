using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Infrastructure;

/// <summary>
/// The body of a registration and of a transfer holds the documented members and nothing else, and the secrets and the
/// personal data of a body never show in its printed form.
/// </summary>
public sealed class CloudflareBodyMapperTests
{
    /// <summary>The domain the tests order.</summary>
    private static readonly CloudflareDomainName Domain = new("example.com");

    /// <summary>Writes a body and reads it back as a tree, the way the wire carries it.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <param name="body">The body.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject Tree<T>(T body)
    {
        return JsonNode.Parse(CloudflareJson.Write(body))?.AsObject()
            ?? throw new InvalidOperationException("The body is not an object.");
    }

    /// <summary>A registration carries the name, the term, the two options and the registrant, as documented.</summary>
    [Fact]
    public void Registration_Body_HoldsTheDocumentedMembers()
    {
        var registration = new CloudflareRegistration(Domain, 2, true, false, FakeContacts.Host());

        var tree = Tree(CloudflareBodyMapper.Registration(registration));

        Assert.Equal(
            new[] { "domain_name", "years", "auto_renew", "privacy_mode", "contacts" },
            tree.Select(pair => pair.Key));
        Assert.Equal("example.com", tree["domain_name"]?.GetValue<string>());
        Assert.Equal(2, tree["years"]?.GetValue<int>());
        Assert.False(tree["auto_renew"]?.GetValue<bool>());
        Assert.Equal("redaction", tree["privacy_mode"]?.GetValue<string>());
    }

    /// <summary>Privacy that is not wanted is asked for as the mode off.</summary>
    [Fact]
    public void Registration_WithoutPrivacy_AsksForTheModeOff()
    {
        var registration = new CloudflareRegistration(Domain, 1, false, true, FakeContacts.Host());

        var tree = Tree(CloudflareBodyMapper.Registration(registration));

        Assert.Equal("off", tree["privacy_mode"]?.GetValue<string>());
        Assert.True(tree["auto_renew"]?.GetValue<bool>());
    }

    /// <summary>The one contact is the registrant, with the complete name in one string and the full address.</summary>
    [Fact]
    public void Registration_Contact_IsTheRegistrantWithTheDocumentedAddress()
    {
        var registration = new CloudflareRegistration(Domain, 1, true, false, FakeContacts.Host());

        var contacts = Tree(CloudflareBodyMapper.Registration(registration))["contacts"]?.AsObject();

        Assert.Equal(new[] { "registrant" }, contacts?.Select(pair => pair.Key));
        var registrant = contacts?["registrant"]?.AsObject();
        Assert.Equal("jane.doe@example.test", registrant?["email"]?.GetValue<string>());
        Assert.Equal("+1.5550100", registrant?["phone"]?.GetValue<string>());
        var postal = registrant?["postal_info"]?.AsObject();
        Assert.Equal("Jane Doe", postal?["name"]?.GetValue<string>());
        Assert.Equal("Example Trading", postal?["organization"]?.GetValue<string>());
        var address = postal?["address"]?.AsObject();
        Assert.Equal("1 Example Street, Suite 2", address?["street"]?.GetValue<string>());
        Assert.Equal("Example City", address?["city"]?.GetValue<string>());
        Assert.Equal("Example State", address?["state"]?.GetValue<string>());
        Assert.Equal("12345", address?["postal_code"]?.GetValue<string>());
        Assert.Equal("US", address?["country_code"]?.GetValue<string>());
    }

    /// <summary>A blank organization and second street line are left out, and the country is upper case.</summary>
    [Fact]
    public void Registration_BlankOptionalFields_AreLeftOut()
    {
        var contact = FakeContacts.Host() with { Organization = "  ", Address2 = null, Country = "us" };
        var registration = new CloudflareRegistration(Domain, 1, true, false, contact);

        var registrant = Tree(CloudflareBodyMapper.Registration(registration))["contacts"]?["registrant"];

        var postal = registrant?["postal_info"]?.AsObject();
        Assert.False(postal?.ContainsKey("organization"));
        Assert.Equal("1 Example Street", postal?["address"]?["street"]?.GetValue<string>());
        Assert.Equal("US", postal?["address"]?["country_code"]?.GetValue<string>());
    }

    /// <summary>A transfer carries the base64 code, the privacy mode and the registrant, and no auto renewal.</summary>
    [Fact]
    public void Transfer_Body_HoldsTheEncodedCodeAndTheDocumentedMembers()
    {
        var transfer = new CloudflareTransfer(Domain, "AUTH-CODE-1234", true, FakeContacts.Host());

        var tree = Tree(CloudflareBodyMapper.Transfer(transfer));

        Assert.Equal(new[] { "auth_code", "privacy_mode", "contacts" }, tree.Select(pair => pair.Key));
        Assert.Equal("QVVUSC1DT0RFLTEyMzQ=", tree["auth_code"]?.GetValue<string>());
        Assert.Equal("redaction", tree["privacy_mode"]?.GetValue<string>());
    }

    /// <summary>The printed form of a body hides the code and the contact.</summary>
    [Fact]
    public void ToString_Bodies_HideTheCodeAndTheContact()
    {
        var ordered = new CloudflareTransfer(Domain, "AUTH-CODE-1234", true, FakeContacts.Host());
        var transfer = CloudflareBodyMapper.Transfer(ordered);
        var registration = CloudflareBodyMapper.Registration(
            new CloudflareRegistration(Domain, 1, true, false, FakeContacts.Host()));

        var texts = new[] { transfer.ToString(), registration.ToString(), transfer.Contacts.ToString() };

        foreach (var text in texts)
        {
            Assert.DoesNotContain("AUTH-CODE-1234", text, StringComparison.Ordinal);
            Assert.DoesNotContain("QVVUSC1DT0RFLTEyMzQ=", text, StringComparison.Ordinal);
            Assert.DoesNotContain("jane.doe@example.test", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Example Street", text, StringComparison.Ordinal);
            Assert.DoesNotContain("5550100", text, StringComparison.Ordinal);
        }
    }

    /// <summary>The records that carry the contact print it masked, down to the address.</summary>
    [Fact]
    public void ToString_ContactWires_HideEveryPersonalMember()
    {
        var registrant = CloudflareContactMapper.ToWire(FakeContacts.Host()).Registrant;

        var texts = new[]
        {
            registrant.ToString(),
            registrant.PostalInfo.ToString(),
            registrant.PostalInfo.Address.ToString(),
        };

        foreach (var text in texts)
        {
            Assert.DoesNotContain("Jane", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Example Trading", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Example City", text, StringComparison.Ordinal);
            Assert.DoesNotContain("12345", text, StringComparison.Ordinal);
        }

        Assert.Contains("US", registrant.PostalInfo.Address.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A transfer without a code leaves the member out; the other members stay.</summary>
    [Fact]
    public void Transfer_WithoutACode_LeavesTheCodeOut()
    {
        var transfer = new CloudflareTransfer(Domain, null, true, FakeContacts.Host());

        var tree = Tree(CloudflareBodyMapper.Transfer(transfer));

        Assert.Equal(new[] { "privacy_mode", "contacts" }, tree.Select(pair => pair.Key));
        Assert.Null(CloudflareBodyMapper.EncodedCode(null));
    }

    /// <summary>The registrant carries the structured phone number in the documented form.</summary>
    [Fact]
    public void ToWire_StructuredPhoneNumber_IsSentInTheDocumentedForm()
    {
        var contact = FakeContacts.Host() with { PhoneNumber = RegistrarPhone.Create(374, "10123456") };

        Assert.Equal("+374.10123456", CloudflareContactMapper.ToWire(contact).Registrant.Phone);
    }
}
