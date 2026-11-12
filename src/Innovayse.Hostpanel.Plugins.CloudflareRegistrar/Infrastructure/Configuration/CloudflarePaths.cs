using System.Globalization;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Configuration;

/// <summary>
/// The one place that builds the paths of the calls. A path is relative to the address of the API, so it has no
/// leading slash and the path of the API is kept. Every segment comes from a checked value (an account or record
/// identifier, a domain name) and every query value is escaped, so nothing the host sends can add a segment or a
/// parameter.
/// </summary>
internal static class CloudflarePaths
{
    /// <summary>The segment that holds the accounts.</summary>
    private const string Accounts = "accounts";

    /// <summary>The segment that holds the registrations of an account.</summary>
    private const string Registrations = "registrations";

    /// <summary>The segment of the domain check.</summary>
    private const string DomainCheck = "domain-check";

    /// <summary>The segment of the transfer eligibility check.</summary>
    private const string TransferCheck = "domain-transfer-check";

    /// <summary>The segment of the transfer in.</summary>
    private const string TransferIn = "transfer-in";

    /// <summary>The path of the zones.</summary>
    private const string Zones = "zones";

    /// <summary>The segment that holds the DNS records of a zone.</summary>
    private const string DnsRecords = "dns_records";

    /// <summary>Gets the path of the registrations of an account.</summary>
    /// <param name="connection">The checked account, which names the environment.</param>
    /// <returns>The path.</returns>
    public static string RegistrationList(CloudflareConnection connection)
    {
        return $"{Product(connection)}/{Registrations}";
    }

    /// <summary>Gets the path of one registration.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Registration(CloudflareConnection connection, CloudflareDomainName domain)
    {
        return $"{RegistrationList(connection)}/{domain.Name}";
    }

    /// <summary>Gets the path of the incoming transfer of a domain.</summary>
    /// <param name="connection">The checked account.</param>
    /// <param name="domain">The checked domain name.</param>
    /// <returns>The path.</returns>
    public static string Transfer(CloudflareConnection connection, CloudflareDomainName domain)
    {
        return $"{Registration(connection, domain)}/{TransferIn}";
    }

    /// <summary>Gets the path of the domain check.</summary>
    /// <param name="connection">The checked account.</param>
    /// <returns>The path.</returns>
    public static string Check(CloudflareConnection connection)
    {
        return $"{Product(connection)}/{DomainCheck}";
    }

    /// <summary>Gets the path of the transfer eligibility check.</summary>
    /// <param name="connection">The checked account.</param>
    /// <returns>The path.</returns>
    public static string TransferEligibility(CloudflareConnection connection)
    {
        return $"{Product(connection)}/{TransferCheck}";
    }

    /// <summary>Gets the path of the zones.</summary>
    /// <returns>The path.</returns>
    public static string ZoneList()
    {
        return Zones;
    }

    /// <summary>Gets the path of the records of a zone.</summary>
    /// <param name="zone">The zone, whose identifier is a checked value.</param>
    /// <returns>The path.</returns>
    public static string Records(CloudflareZone zone)
    {
        return $"{Zones}/{zone.Id}/{DnsRecords}";
    }

    /// <summary>Gets the path of one record of a zone.</summary>
    /// <param name="zone">The zone, whose identifier is a checked value.</param>
    /// <param name="recordId">The identifier of the record, a checked value.</param>
    /// <returns>The path.</returns>
    public static string Record(CloudflareZone zone, string recordId)
    {
        return $"{Records(zone)}/{recordId}";
    }

    /// <summary>Gets the path of the Registrar of an account, in the environment the connection asks for.</summary>
    /// <param name="connection">The checked account.</param>
    /// <returns>The path.</returns>
    private static string Product(CloudflareConnection connection)
    {
        return $"{Accounts}/{connection.AccountId}/{CloudflareEndpoints.SegmentOf(connection.Environment)}";
    }

    /// <summary>Appends a query to a path.</summary>
    /// <param name="path">The path.</param>
    /// <param name="parameters">The names and values of the parameters, in order. A value is escaped.</param>
    /// <returns>The path and query.</returns>
    public static string WithQuery(string path, params (string Key, string Value)[] parameters)
    {
        var query = string.Join(
            '&',
            parameters.Select(parameter => $"{parameter.Key}={Uri.EscapeDataString(parameter.Value)}"));
        return query.Length == 0 ? path : $"{path}?{query}";
    }

    /// <summary>Writes a number as a query value.</summary>
    /// <param name="number">The number.</param>
    /// <returns>The number in invariant digits.</returns>
    public static string Number(int number)
    {
        return number.ToString(CultureInfo.InvariantCulture);
    }
}
