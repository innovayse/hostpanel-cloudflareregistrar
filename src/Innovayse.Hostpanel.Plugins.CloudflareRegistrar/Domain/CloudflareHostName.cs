namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The one place that decides whether a text can be a host name, and that turns a record name relative to a zone into
/// the complete name Cloudflare wants and back. A name is checked before it is put into an address or a body, so a
/// value from the host can never add a path segment, a dot segment or a query to a call.
/// </summary>
internal static class CloudflareHostName
{
    /// <summary>The name of the zone apex in a record, as the host writes it.</summary>
    public const string Apex = "@";

    /// <summary>The label that stands for any label in a record name.</summary>
    private const string Wildcard = "*";

    /// <summary>The character that separates the labels of a name.</summary>
    private const char Dot = '.';

    /// <summary>Tells whether a label can be a part of a domain name.</summary>
    /// <param name="label">The label, without dots.</param>
    /// <returns>True for 1 to 63 ASCII letters, digits and hyphens that neither start nor end with a hyphen.</returns>
    public static bool IsLabel(string label)
    {
        return label.Length is >= CloudflareLimits.MinLength and <= CloudflareLimits.MaxLabelLength
            && label[0] != '-'
            && label[^1] != '-'
            && label.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }

    /// <summary>Puts a domain name in its one canonical form.</summary>
    /// <param name="text">The text the host sent.</param>
    /// <returns>
    /// The name in lower case without a trailing dot, or null when it is empty, too long, has fewer than two labels or
    /// has a label that is not valid.
    /// </returns>
    public static string? Normalize(string? text)
    {
        var name = text?.Trim().TrimEnd(Dot).ToLowerInvariant();
        if (string.IsNullOrEmpty(name) || name.Length > CloudflareLimits.MaxNameLength)
        {
            return null;
        }

        var labels = name.Split(Dot);
        return labels.Length >= 2 && labels.All(IsLabel) ? name : null;
    }

    /// <summary>Tells whether a text can be the name of a DNS record inside a zone.</summary>
    /// <param name="host">The record name relative to the zone: the apex sign, a label, or labels with dots.</param>
    /// <returns>
    /// True for the apex sign or for labels of letters, digits, hyphens and underscores, a label being also allowed to
    /// be a single wildcard. Empty labels are refused, so a name can never be a dot segment.
    /// </returns>
    public static bool IsRecordName(string? host)
    {
        if (string.IsNullOrEmpty(host) || host.Length > CloudflareLimits.MaxNameLength)
        {
            return false;
        }

        return host == Apex || host.Split(Dot).All(IsRecordLabel);
    }

    /// <summary>Builds the complete name of a record from its name relative to the zone.</summary>
    /// <param name="host">The relative name, already checked with <see cref="IsRecordName"/>.</param>
    /// <param name="zone">The name of the zone, in its canonical form.</param>
    /// <returns>The zone name for the apex sign, otherwise the host in lower case followed by the zone name.</returns>
    public static string Qualify(string host, string zone)
    {
        return host == Apex ? zone : host.ToLowerInvariant() + Dot + zone;
    }

    /// <summary>Reads the name of a record Cloudflare returned relative to its zone.</summary>
    /// <param name="name">The complete name of the record.</param>
    /// <param name="zone">The name of the zone, in its canonical form.</param>
    /// <returns>
    /// The apex sign for the zone itself, the labels in front of the zone name for a record below it, and null for a
    /// name that is not in the zone.
    /// </returns>
    public static string? Relative(string name, string zone)
    {
        var lower = name.ToLowerInvariant();
        if (lower == zone)
        {
            return Apex;
        }

        var suffix = Dot + zone;
        return lower.Length > suffix.Length && lower.EndsWith(suffix, StringComparison.Ordinal)
            ? lower[..^suffix.Length]
            : null;
    }

    /// <summary>Tells whether a label can be a part of a record name.</summary>
    /// <param name="label">The label, without dots.</param>
    /// <returns>True for a single wildcard or 1 to 63 letters, digits, hyphens and underscores.</returns>
    private static bool IsRecordLabel(string label)
    {
        return label == Wildcard
            || (label.Length is >= CloudflareLimits.MinLength and <= CloudflareLimits.MaxLabelLength
                && label.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'));
    }
}
