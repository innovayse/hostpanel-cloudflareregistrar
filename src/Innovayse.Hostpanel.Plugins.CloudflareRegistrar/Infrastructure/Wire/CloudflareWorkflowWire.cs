using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

/// <summary>
/// The status of a registration, a transfer or an update workflow, in Cloudflare's JSON. The error of a failed workflow
/// is not read: its code is not documented, and its message can echo what the caller sent.
/// </summary>
/// <param name="State">The state word.</param>
/// <param name="Completed">Whether the workflow reached a terminal state.</param>
/// <param name="Context">The data of the workflow; only the finished registration is read from it.</param>
internal sealed record CloudflareWorkflowWire(
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("completed")] bool? Completed,
    [property: JsonPropertyName("context")] CloudflareWorkflowContextWire? Context);
