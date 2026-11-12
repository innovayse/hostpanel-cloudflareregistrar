namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// What the registration schema of an extension asks of the caller beyond what the plugin sends: the plugin sends the
/// registrant and the options of the host, and neither the registry specific contact values nor the acknowledgements.
/// </summary>
/// <param name="NeedsContactExtensions">Whether the schema defines <c>contact_extensions</c>.</param>
/// <param name="NeedsAcknowledgements">Whether the schema defines <c>acknowledgements</c>.</param>
internal sealed record CloudflareExtension(bool NeedsContactExtensions, bool NeedsAcknowledgements)
{
    /// <summary>Gets a value that says whether a registration with what the plugin sends can be accepted.</summary>
    public bool CanBeRegistered => !NeedsContactExtensions && !NeedsAcknowledgements;
}
