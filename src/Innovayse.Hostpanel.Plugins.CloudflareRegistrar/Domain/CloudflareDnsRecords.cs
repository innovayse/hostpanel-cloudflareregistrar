using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The rules about DNS records in one place: which records the plugin can write, and when two records are the same.
/// Cloudflare gives every record an identifier, but the host keeps none, so a record is found by its type, name and
/// value.
/// </summary>
internal static class CloudflareDnsRecords
{
    /// <summary>
    /// Tells whether the plugin can read and write records of a type. A service record keeps its port and weight in a
    /// data object, and the contract does not say how those are carried in the value, so it is not supported.
    /// </summary>
    /// <param name="type">The record type.</param>
    /// <returns>True for A, AAAA, CNAME, MX, TXT, NS and CAA.</returns>
    public static bool IsSupported(RegistrarDnsRecordType type)
    {
        return type is RegistrarDnsRecordType.A
            or RegistrarDnsRecordType.Aaaa
            or RegistrarDnsRecordType.Cname
            or RegistrarDnsRecordType.Mx
            or RegistrarDnsRecordType.Txt
            or RegistrarDnsRecordType.Ns
            or RegistrarDnsRecordType.Caa;
    }

    /// <summary>Tells whether Cloudflare can proxy the records of a type.</summary>
    /// <param name="type">The record type.</param>
    /// <returns>True for A, AAAA and CNAME, the records that resolve a name to an address.</returns>
    public static bool IsProxyable(RegistrarDnsRecordType type)
    {
        return type is RegistrarDnsRecordType.A or RegistrarDnsRecordType.Aaaa or RegistrarDnsRecordType.Cname;
    }

    /// <summary>Tells whether a record names something the plugin can look for in a zone.</summary>
    /// <param name="record">The record, as the host holds it. Its time to live is not looked at.</param>
    /// <returns>True for a supported type, a valid name and a value; a CAA value must be readable.</returns>
    public static bool IsFindable(RegistrarDnsRecord record)
    {
        return IsSupported(record.Type)
            && CloudflareHostName.IsRecordName(record.Host)
            && !string.IsNullOrWhiteSpace(record.Value)
            && (record.Type != RegistrarDnsRecordType.Caa || CloudflareCaa.TryParse(record.Value) is not null);
    }

    /// <summary>Tells whether a record is one the plugin can send.</summary>
    /// <param name="record">The record.</param>
    /// <returns>
    /// True for a supported type, a valid name, a value, a time to live that is zero (automatic) or within the
    /// documented range and, for MX, a priority within the documented range. A proxied record must be of a type
    /// Cloudflare can proxy and its time to live must be automatic, which is the only one a proxied record has.
    /// </returns>
    public static bool IsAcceptable(RegistrarDnsRecord record)
    {
        return IsFindable(record)
            && (record.Ttl == 0 || record.Ttl is >= CloudflareLimits.MinTtl and <= CloudflareLimits.MaxTtl)
            && (record.Type != RegistrarDnsRecordType.Mx
                || record.Priority is >= 0 and <= CloudflareLimits.MaxPriority)
            && (record.Proxied != true || (IsProxyable(record.Type) && record.Ttl == 0));
    }

    /// <summary>Tells whether two records belong to the same set: the same type and the same name.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <returns>True when type and name agree; the name ignores case.</returns>
    public static bool InSameSet(RegistrarDnsRecord first, RegistrarDnsRecord second)
    {
        return first.Type == second.Type && string.Equals(first.Host, second.Host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether two records are the same record: the same set and the same value.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <returns>
    /// True when the set agrees and the value agrees. A text record is compared exactly; the other values ignore case
    /// and a trailing dot. A mail exchanger also needs the same priority, and a CAA record the same flags, tag and
    /// value, whatever the case of the tag.
    /// </returns>
    public static bool Same(RegistrarDnsRecord first, RegistrarDnsRecord second)
    {
        if (!InSameSet(first, second))
        {
            return false;
        }

        if (first.Type == RegistrarDnsRecordType.Mx && first.Priority != second.Priority)
        {
            return false;
        }

        if (first.Type == RegistrarDnsRecordType.Txt)
        {
            return string.Equals(first.Value, second.Value, StringComparison.Ordinal);
        }

        if (first.Type == RegistrarDnsRecordType.Caa)
        {
            return CloudflareCaa.TryParse(first.Value) is { } caa && caa == CloudflareCaa.TryParse(second.Value);
        }

        return string.Equals(Plain(first.Value), Plain(second.Value), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether a record the zone holds already has the content that was asked for.</summary>
    /// <param name="held">The record the zone holds.</param>
    /// <param name="wanted">
    /// The record that was asked for. A time to live of zero means any, and a proxy flag or a comment that is not
    /// stated (null) means any, so a change never touches what the host did not name. The proxy flag of a type that
    /// cannot be proxied is not compared.
    /// </param>
    /// <returns>
    /// True when it is the same record and the time to live, the proxy flag and the comment agree or were not asked
    /// for. A comment that Cloudflare holds as none and the host states as empty agree.
    /// </returns>
    public static bool Satisfies(RegistrarDnsRecord held, RegistrarDnsRecord wanted)
    {
        return Same(held, wanted)
            && (wanted.Ttl == 0 || held.Ttl == wanted.Ttl)
            && (wanted.Proxied is null || !IsProxyable(wanted.Type) || held.Proxied == wanted.Proxied)
            && (wanted.Comment is null
                || string.Equals(held.Comment ?? string.Empty, wanted.Comment, StringComparison.Ordinal));
    }

    /// <summary>Puts a record value in the form two values are compared in.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value without surrounding white space or a trailing dot.</returns>
    private static string Plain(string value)
    {
        return value.Trim().TrimEnd('.');
    }
}
