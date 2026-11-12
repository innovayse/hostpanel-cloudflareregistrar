using System.Text;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Infrastructure.Mapping;

/// <summary>
/// Converts the text of a TXT record between the plain text the host uses and the form Cloudflare uses: one or more
/// quoted character strings (RFC 1035), in which a quote or a backslash is written with a backslash in front of it.
/// Cloudflare splits a string longer than 255 bytes by itself, so the plain text is written as one string.
/// </summary>
internal static class CloudflareTxt
{
    /// <summary>The character that opens and closes a character string.</summary>
    private const char Quote = '"';

    /// <summary>The character that escapes a quote or a backslash.</summary>
    private const char Escape = '\\';

    /// <summary>Writes plain text as one quoted character string.</summary>
    /// <param name="text">The plain text.</param>
    /// <returns>The text between quotes, with every quote and backslash escaped.</returns>
    public static string Quoted(string text)
    {
        var builder = new StringBuilder(text.Length + 2).Append(Quote);
        foreach (var character in text)
        {
            if (character is Quote or Escape)
            {
                builder.Append(Escape);
            }

            builder.Append(character);
        }

        return builder.Append(Quote).ToString();
    }

    /// <summary>Reads the quoted character strings of a record back into plain text.</summary>
    /// <param name="content">The content as Cloudflare returned it.</param>
    /// <returns>
    /// The strings joined without a separator, or null when the content is not one or more quoted strings separated by
    /// white space, or has an escape other than a backslash in front of a quote or a backslash.
    /// </returns>
    public static string? Unquoted(string content)
    {
        var builder = new StringBuilder();
        var index = 0;
        while (index < content.Length)
        {
            if (char.IsWhiteSpace(content[index]))
            {
                index++;
                continue;
            }

            if (content[index] != Quote)
            {
                return null;
            }

            index++;
            while (true)
            {
                if (index >= content.Length)
                {
                    return null;
                }

                var character = content[index++];
                if (character == Quote)
                {
                    break;
                }

                if (character == Escape)
                {
                    if (index >= content.Length || content[index] is not (Quote or Escape))
                    {
                        return null;
                    }

                    character = content[index++];
                }

                builder.Append(character);
            }
        }

        return builder.Length == 0 && content.Trim().Length == 0 ? null : builder.ToString();
    }
}
