namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Configuration;

/// <summary>The names of the query parameters the plugin sends, as the documentation spells them.</summary>
internal static class CloudflareQueryKeys
{
    /// <summary>The name filter of the zone list and of the record list; an exact match.</summary>
    public const string Name = "name";

    /// <summary>The account filter of the zone list.</summary>
    public const string AccountId = "account.id";

    /// <summary>The type filter of the record list.</summary>
    public const string Type = "type";

    /// <summary>The page number of a list.</summary>
    public const string Page = "page";

    /// <summary>The page size of a list of zones, records or registrations.</summary>
    public const string PerPage = "per_page";

    /// <summary>The cursor of the page of the list of registrations.</summary>
    public const string Cursor = "cursor";

    /// <summary>The term of a domain search.</summary>
    public const string Term = "q";

    /// <summary>The most names a domain search returns.</summary>
    public const string Limit = "limit";
}
