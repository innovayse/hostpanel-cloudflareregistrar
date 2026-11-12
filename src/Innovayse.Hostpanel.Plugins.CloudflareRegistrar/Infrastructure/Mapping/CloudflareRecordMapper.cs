using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// The one place that turns a DNS record of the contract into the wire shape and back. The type words are matched
/// against an explicit table, a record name is made complete with the zone name and made relative again, a time to live
/// of zero stands for the automatic one, and the text of a TXT record is quoted and unquoted.
/// </summary>
internal static class CloudflareRecordMapper
{
    /// <summary>The type words the plugin reads and writes.</summary>
    private static readonly Dictionary<string, RegistrarDnsRecordType> Types = new(StringComparer.Ordinal)
    {
        ["A"] = RegistrarDnsRecordType.A,
        ["AAAA"] = RegistrarDnsRecordType.Aaaa,
        ["CNAME"] = RegistrarDnsRecordType.Cname,
        ["MX"] = RegistrarDnsRecordType.Mx,
        ["TXT"] = RegistrarDnsRecordType.Txt,
        ["NS"] = RegistrarDnsRecordType.Ns,
    };

    /// <summary>Gets the word Cloudflare uses for a record type.</summary>
    /// <param name="type">The type, which the plugin supports.</param>
    /// <returns>The word.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The type is not one the plugin supports.</exception>
    public static string WordOf(RegistrarDnsRecordType type)
    {
        return Types.FirstOrDefault(pair => pair.Value == type).Key
            ?? throw new ArgumentOutOfRangeException(nameof(type), type, "Not a supported record type.");
    }

    /// <summary>Reads a record Cloudflare returned.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="zone">The zone the record belongs to.</param>
    /// <param name="wire">The record as Cloudflare wrote it.</param>
    /// <returns>
    /// The record with the identifier Cloudflare gave it, or null when its type is one the plugin does not represent.
    /// </returns>
    /// <exception cref="CloudflareUnavailableException">
    /// A record of a supported type lacks a member, has an identifier or a name that cannot be used, or has a text that
    /// is not quoted.
    /// </exception>
    public static RegistrarDnsRecord? FromWire(string operation, CloudflareZone zone, CloudflareRecordWire wire)
    {
        if (wire.Type is null || !Types.TryGetValue(wire.Type, out var type))
        {
            return null;
        }

        if (wire.Id is not { } id || !CloudflareConnection.IsIdentifier(id))
        {
            throw Unexpected(operation, "a record has no usable identifier");
        }

        var host = wire.Name is null ? null : CloudflareHostName.Relative(wire.Name, zone.Name.Name);
        if (host is null || wire.Content is null || wire.Ttl is not { } ttl)
        {
            throw Unexpected(operation, "a record lacks its name, its content or its time to live");
        }

        var value = type == RegistrarDnsRecordType.Txt
            ? CloudflareTxt.Unquoted(wire.Content) ?? throw Unexpected(operation, "a text record is not quoted")
            : wire.Content;
        var priority = type == RegistrarDnsRecordType.Mx
            ? wire.Priority ?? throw Unexpected(operation, "a mail exchanger has no priority")
            : (int?)null;
        return new RegistrarDnsRecord(id, type, host, value, ttl == CloudflareLimits.AutomaticTtl ? 0 : ttl, priority);
    }

    /// <summary>Builds the body that adds or changes a record.</summary>
    /// <param name="zone">The zone the record belongs to.</param>
    /// <param name="record">The record, accepted by <see cref="CloudflareDnsRecords.IsAcceptable"/>.</param>
    /// <returns>The body.</returns>
    public static CloudflareRecordBodyWire ToBody(CloudflareZone zone, RegistrarDnsRecord record)
    {
        return new CloudflareRecordBodyWire(
            WordOf(record.Type),
            CloudflareHostName.Qualify(record.Host, zone.Name.Name),
            record.Type == RegistrarDnsRecordType.Txt ? CloudflareTxt.Quoted(record.Value) : record.Value.Trim(),
            record.Ttl == 0 ? CloudflareLimits.AutomaticTtl : record.Ttl,
            record.Type == RegistrarDnsRecordType.Mx ? record.Priority : null);
    }

    /// <summary>Builds the exception for an answer that is not what the documentation describes.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="detail">A fixed phrase that says what was wrong.</param>
    /// <returns>The exception.</returns>
    private static CloudflareUnavailableException Unexpected(string operation, string detail)
    {
        return new CloudflareUnavailableException(operation, CloudflareFailureKind.Unexpected, detail: detail);
    }
}
