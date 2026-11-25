using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// The one helper that finds the repository and reads what ships from it: the manifest as written, any file by its path
/// below the root, and the size inside the header of a WebP image. Every test that needs a file of the repository goes
/// through here, so none of them walks up the folders itself.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>The folder of the plugin project below the repository root.</summary>
    public const string ProjectFolder = "src/Innovayse.Hostpanel.Plugins.CloudflareRegistrar";

    /// <summary>The number of bytes a WebP file needs before its size can be read.</summary>
    private const int MinimumWebpBytes = 30;

    /// <summary>
    /// The number of bytes a PNG file needs before its size can be read: the signature and the image header chunk.
    /// </summary>
    private const int MinimumPngBytes = 24;

    /// <summary>The eight bytes every PNG file starts with.</summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file was found above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Builds the full path of a file of the repository.</summary>
    /// <param name="relativePath">The path below the root, with forward slashes.</param>
    /// <returns>The full path.</returns>
    public static string PathOf(string relativePath)
    {
        return Path.Combine(Root(), relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>Reads a text file of the repository.</summary>
    /// <param name="relativePath">The path below the root, with forward slashes.</param>
    /// <returns>The text.</returns>
    public static string ReadText(string relativePath)
    {
        return File.ReadAllText(PathOf(relativePath));
    }

    /// <summary>Reads the manifest as it is written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadText(ProjectFolder + "/plugin.json"));
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or null when the content is not a lossy, lossless or extended WebP image.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinimumWebpBytes
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        switch (Encoding.ASCII.GetString(bytes, 12, 4))
        {
            case "VP8 ":
                return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, 21);
                return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
            case "VP8X":
                var width = (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1;
                var height = (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1;
                return (width, height);
            default:
                return null;
        }
    }

    /// <summary>Reads the pixel size of a PNG image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content does not start with the PNG signature and an
    /// image header chunk.
    /// </returns>
    public static (int Width, int Height)? ReadPngSize(byte[] bytes)
    {
        if (bytes.Length < MinimumPngBytes
            || !bytes.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature)
            || Encoding.ASCII.GetString(bytes, 12, 4) != "IHDR")
        {
            return null;
        }

        return (
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)),
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }
}
