using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>A registration, checked and ready to be sent.</summary>
/// <param name="Domain">The domain.</param>
/// <param name="Years">The term, from 1 to 10 years.</param>
/// <param name="Privacy">Whether WHOIS redaction is wanted.</param>
/// <param name="AutoRenew">Whether Cloudflare should renew the domain by itself.</param>
/// <param name="Contact">The registrant. Personal data: the record prints it masked.</param>
internal sealed record CloudflareRegistration(
    CloudflareDomainName Domain,
    int Years,
    bool Privacy,
    bool AutoRenew,
    RegistrarContact Contact);
