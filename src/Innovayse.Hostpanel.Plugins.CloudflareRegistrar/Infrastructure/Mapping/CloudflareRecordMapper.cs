using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// The one place that turns a DNS record of the contract into the wire shape and back. The type words are matched
/// against an explicit table, a record name is made complete with the zone name and made relative again, a time to live
/// of zero stands for the automatic one, the text of a TXT record is quoted and unquoted, and a CAA record is carried
/// as its flags, tag and value. The proxy flag and the comment travel both ways, and the proxy flag only for the types
/// Cloudflare can proxy.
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
        ["CAA"] = RegistrarDnsRecordType.Caa,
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
            throw CloudflareUnavailableException.Unexpected(operation, "a record has no usable identifier");
        }

        var host = wire.Name is null ? null : CloudflareHostName.Relative(wire.Name, zone.Name.Name);
        var content = type == RegistrarDnsRecordType.Caa ? CaaText(operation, wire.Data) : wire.Content;
        if (host is null || content is null || wire.Ttl is not { } ttl)
        {
            throw CloudflareUnavailableException.Unexpected(
                operation,
                "a record lacks its name, its content or its time to live");
        }

        var value = type == RegistrarDnsRecordType.Txt
            ? CloudflareTxt.Unquoted(content) ?? throw CloudflareUnavailableException.Unexpected(
                operation,
                "a text record is not quoted")
            : content;
        var priority = type == RegistrarDnsRecordType.Mx
            ? wire.Priority ?? throw CloudflareUnavailableException.Unexpected(
                operation,
                "a mail exchanger has no priority")
            : (int?)null;
        return new RegistrarDnsRecord(id, type, host, value, ttl == CloudflareLimits.AutomaticTtl ? 0 : ttl, priority)
        {
            Proxied = wire.Proxied,
            Comment = wire.Comment,
        };
    }

    /// <summary>Builds the body that adds or changes a record.</summary>
    /// <param name="zone">The zone the record belongs to.</param>
    /// <param name="record">The record, accepted by <see cref="CloudflareDnsRecords.IsAcceptable"/>.</param>
    /// <returns>The body.</returns>
    /// <exception cref="InvalidOperationException">The value of a CAA record cannot be read.</exception>
    public static CloudflareRecordBodyWire ToBody(CloudflareZone zone, RegistrarDnsRecord record)
    {
        var caa = record.Type == RegistrarDnsRecordType.Caa
            ? CloudflareCaa.TryParse(record.Value)
                ?? throw new InvalidOperationException("The value of a CAA record is not accepted.")
            : null;
        return new CloudflareRecordBodyWire(
            WordOf(record.Type),
            CloudflareHostName.Qualify(record.Host, zone.Name.Name),
            caa is null ? ContentOf(record) : null,
            record.Ttl == 0 ? CloudflareLimits.AutomaticTtl : record.Ttl,
            record.Type == RegistrarDnsRecordType.Mx ? record.Priority : null,
            CloudflareDnsRecords.IsProxyable(record.Type) ? record.Proxied : null,
            record.Comment,
            caa is null ? null : new CloudflareCaaDataWire(caa.Flags, caa.Tag, caa.Value));
    }

    /// <summary>Writes the value of a record that is not CAA as Cloudflare takes it.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The text quoted for a TXT record, the trimmed value for any other.</returns>
    private static string ContentOf(RegistrarDnsRecord record)
    {
        return record.Type == RegistrarDnsRecordType.Txt ? CloudflareTxt.Quoted(record.Value) : record.Value.Trim();
    }

    /// <summary>Reads the members of a CAA record Cloudflare returned into the text the contract carries.</summary>
    /// <param name="operation">The name of the operation.</param>
    /// <param name="data">The members as Cloudflare wrote them.</param>
    /// <returns>The flags, the tag and the quoted value.</returns>
    /// <exception cref="CloudflareUnavailableException">
    /// A CAA record lacks its flags, its tag or its value, or they are not a valid CAA record.
    /// </exception>
    private static string CaaText(string operation, CloudflareCaaDataWire? data)
    {
        var caa = data is { Flags: { } flags, Tag: { } tag, Value: { } value }
            ? CloudflareCaa.TryParse(new CloudflareCaa(flags, tag.ToLowerInvariant(), value).ToText())
            : null;
        return caa?.ToText()
            ?? throw CloudflareUnavailableException.Unexpected(operation, "a CAA record lacks its flags, tag or value");
    }
}
