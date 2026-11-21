using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;

/// <summary>
/// The content of a CAA record: the flags, the tag and the value, which the contract carries as one text
/// (<c>0 issue "ca.example"</c>) and Cloudflare carries as three members. This is the one place that reads and writes
/// the text.
/// </summary>
/// <param name="Flags">The flags, from 0 to 255.</param>
/// <param name="Tag">The property the record controls, in lower case, such as <c>issue</c>.</param>
/// <param name="Value">The value of the property, without quotes.</param>
internal sealed record CloudflareCaa(int Flags, string Tag, string Value)
{
    /// <summary>The highest value of the flags.</summary>
    private const int MaxFlags = 255;

    /// <summary>The quote that surrounds the value.</summary>
    private const char Quote = '"';

    /// <summary>Reads the text of a CAA record.</summary>
    /// <param name="text">The flags, the tag and the value, separated by white space; the value may be quoted.</param>
    /// <returns>
    /// The content, or null when the text has no flags from 0 to 255, no tag of letters and digits, or a value that is
    /// neither one unquoted word nor a quoted text without a quote inside.
    /// </returns>
    public static CloudflareCaa? TryParse(string? text)
    {
        var parts = text?.Trim().Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts is not { Length: 3 }
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var flags)
            || flags > MaxFlags
            || !parts[1].All(char.IsAsciiLetterOrDigit))
        {
            return null;
        }

        var value = parts[2].Trim();
        var quoted = value.Length >= 2 && value[0] == Quote && value[^1] == Quote;
        var inner = quoted ? value[1..^1] : value;
        var valid = quoted
            ? !inner.Contains(Quote)
            : inner.All(character => character != Quote && !char.IsWhiteSpace(character));
        return valid ? new CloudflareCaa(flags, parts[1].ToLowerInvariant(), inner) : null;
    }

    /// <summary>Writes the content as the contract carries it.</summary>
    /// <returns>The flags, the tag and the quoted value, separated by single spaces.</returns>
    public string ToText()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{Flags} {Tag} {Quote}{Value}{Quote}");
    }
}
