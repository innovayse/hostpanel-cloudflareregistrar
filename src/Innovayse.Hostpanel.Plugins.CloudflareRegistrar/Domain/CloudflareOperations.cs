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

    /// <summary>Lists the registrations of the account.</summary>
    public const string ListRegistrations = "ListRegistrations";

    /// <summary>Finds the zone of a domain.</summary>
    public const string GetZone = "GetZone";

    /// <summary>Reads the records of a zone.</summary>
    public const string GetRecords = "GetRecords";

    /// <summary>Adds a record to a zone.</summary>
    public const string AddRecord = "AddRecord";

    /// <summary>Changes a record of a zone.</summary>
    public const string UpdateRecord = "UpdateRecord";

    /// <summary>Removes a record from a zone.</summary>
    public const string DeleteRecord = "DeleteRecord";
}
