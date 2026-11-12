using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>The data of a workflow, in Cloudflare's JSON. Every member but the registration is left unread.</summary>
/// <param name="Registration">The finished registration, which a succeeded registration workflow carries.</param>
internal sealed record CloudflareWorkflowContextWire(
    [property: JsonPropertyName("registration")] CloudflareRegistrationWire? Registration);
