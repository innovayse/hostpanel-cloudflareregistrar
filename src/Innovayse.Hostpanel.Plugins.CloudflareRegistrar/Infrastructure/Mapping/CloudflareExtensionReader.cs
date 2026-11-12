using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Turns the description of an extension into what the plugin needs to know before it registers a name: whether the
/// registration schema asks for registry specific contact values or for acknowledgements. A schema <em>defines</em> a
/// member when it lists it among its properties or its required members.
/// </summary>
internal static class CloudflareExtensionReader
{
    /// <summary>The member of a registration that carries the registry specific contact values.</summary>
    private const string ContactExtensions = "contact_extensions";

    /// <summary>The member of a registration that carries the acknowledgements of an extension.</summary>
    private const string Acknowledgements = "acknowledgements";

    /// <summary>Reads an extension.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="wire">The extension as Cloudflare wrote it.</param>
    /// <returns>What the registration schema of the extension asks of the caller.</returns>
    /// <exception cref="CloudflareUnavailableException">The extension has no registration schema.</exception>
    public static CloudflareExtension Read(string operation, CloudflareExtensionWire wire)
    {
        var schema = wire.RegistrationSchema
            ?? throw CloudflareUnavailableException.Unexpected(operation, "the extension has no registration schema");
        return new CloudflareExtension(Defines(schema, ContactExtensions), Defines(schema, Acknowledgements));
    }

    /// <summary>Tells whether a schema defines a member of the registration.</summary>
    /// <param name="schema">The schema.</param>
    /// <param name="member">The name of the member.</param>
    /// <returns>True when the member is among the properties or the required members of the schema.</returns>
    private static bool Defines(CloudflareSchemaWire schema, string member)
    {
        return schema.Properties?.ContainsKey(member) == true || schema.Required?.Contains(member) == true;
    }
}
