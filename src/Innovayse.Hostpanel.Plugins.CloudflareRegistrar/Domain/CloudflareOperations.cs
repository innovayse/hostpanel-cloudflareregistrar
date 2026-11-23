using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The names of the calls the plugin makes to Cloudflare. They are the plugin's own words: they appear in log lines and
/// in the message of an exception, and they never carry a domain, a contact or a credential.
/// </summary>
internal static class CloudflareOperations
{
    /// <summary>Reads one registration of the account.</summary>
    public const string GetRegistration = "GetRegistration";

    /// <summary>Asks whether a domain can be registered.</summary>
    public const string CheckAvailability = "CheckAvailability";

    /// <summary>Registers a domain.</summary>
    public const string Register = "Register";

    /// <summary>Asks whether a domain can be transferred in.</summary>
    public const string CheckTransfer = "CheckTransfer";

    /// <summary>Starts an incoming transfer.</summary>
    public const string TransferIn = "TransferIn";

    /// <summary>Switches the automatic renewal of a registration.</summary>
    public const string SetAutoRenew = "SetAutoRenew";

    /// <summary>Reads where the registration workflow of a domain stands.</summary>
    public const string GetRegistrationStatus = "GetRegistrationStatus";

    /// <summary>Reads where the incoming transfer workflow of a domain stands.</summary>
    public const string GetTransferStatus = "GetTransferStatus";

    /// <summary>Reads where the update workflow of a registration stands.</summary>
    public const string GetUpdateStatus = "GetUpdateStatus";

    /// <summary>Reads what the registration schema of an extension asks of the caller.</summary>
    public const string GetExtension = "GetExtension";

    /// <summary>Lists the registrations of the account.</summary>
    public const string ListRegistrations = "ListRegistrations";

    /// <summary>Searches for domain names that match a term.</summary>
    public const string SearchDomains = "SearchDomains";

    /// <summary>Finds the zone of a domain.</summary>
    public const string GetZone = "GetZone";

    /// <summary>Reads the records of a zone.</summary>
    public const string GetRecords = "GetRecords";

    /// <summary>Reads the DNSSEC of a zone.</summary>
    public const string GetDnssec = "GetDnssec";

    /// <summary>Switches the DNSSEC of a zone off.</summary>
    public const string DisableDnssec = "DisableDnssec";

    /// <summary>Adds a record to a zone.</summary>
    public const string AddRecord = "AddRecord";

    /// <summary>Changes a record of a zone.</summary>
    public const string UpdateRecord = "UpdateRecord";

    /// <summary>Removes a record from a zone.</summary>
    public const string DeleteRecord = "DeleteRecord";

    /// <summary>Gets the name of the call that reads the status of a kind of workflow.</summary>
    /// <param name="kind">The kind of workflow.</param>
    /// <returns>The operation name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
    public static string StatusOf(CloudflareWorkflowKind kind)
    {
        return kind switch
        {
            CloudflareWorkflowKind.Registration => GetRegistrationStatus,
            CloudflareWorkflowKind.Transfer => GetTransferStatus,
            CloudflareWorkflowKind.Update => GetUpdateStatus,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of workflow."),
        };
    }
}
