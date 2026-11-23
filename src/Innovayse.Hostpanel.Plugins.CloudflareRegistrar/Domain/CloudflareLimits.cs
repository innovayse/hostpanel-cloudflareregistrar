namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>The limits the plugin applies itself, so a bad input is refused before anything is sent.</summary>
internal static class CloudflareLimits
{
    /// <summary>The shortest name, label, credential or identifier the plugin accepts.</summary>
    public const int MinLength = 1;

    /// <summary>The longest identifier of an account, a zone or a record; the API documents 32 characters.</summary>
    public const int MaxIdentifierLength = 32;

    /// <summary>The longest API token the plugin sends in the authorization header, in characters.</summary>
    public const int MaxCredentialLength = 128;

    /// <summary>The fewest years a registration may cover.</summary>
    public const int MinYears = 1;

    /// <summary>The most years a registration may cover; the API accepts 1 to 10.</summary>
    public const int MaxYears = 10;

    /// <summary>The longest domain name, in characters, without a trailing dot.</summary>
    public const int MaxNameLength = 253;

    /// <summary>The longest label of a domain name, in characters.</summary>
    public const int MaxLabelLength = 63;

    /// <summary>The fewest seconds a record may live when its time to live is not automatic.</summary>
    public const int MinTtl = 60;

    /// <summary>The most seconds a record may live.</summary>
    public const int MaxTtl = 86400;

    /// <summary>The time to live that stands for "automatic" in the API.</summary>
    public const int AutomaticTtl = 1;

    /// <summary>The highest priority of a mail exchanger record.</summary>
    public const int MaxPriority = 65535;

    /// <summary>The number of records the plugin asks for on each page of a zone.</summary>
    public const int RecordsPerPage = 100;

    /// <summary>The most pages of records the plugin reads for one call; a longer zone is not read.</summary>
    public const int MaxRecordPages = 100;

    /// <summary>The fewest names a search for suggestions may ask for.</summary>
    public const int MinSuggestions = 1;

    /// <summary>The number of registrations the plugin asks for on the one page the connection test reads.</summary>
    public const int ProbePageSize = 1;

    /// <summary>The number of registrations the plugin asks for on each page of the list the host imports.</summary>
    public const int ListPageSize = 50;

    /// <summary>The longest cursor of the list of registrations, in characters; the API documents 256.</summary>
    public const int MaxCursorLength = 256;

    /// <summary>The most bytes of one answer the plugin reads; a longer answer is not Cloudflare's.</summary>
    public const int MaxResponseBytes = 4 * 1024 * 1024;

    /// <summary>The longest a whole call may take, from the request to the last byte of the answer.</summary>
    public static readonly TimeSpan ResponseDeadline = TimeSpan.FromSeconds(30);
}
