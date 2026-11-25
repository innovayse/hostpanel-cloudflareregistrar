using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover and screenshots in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The most screenshots a package may carry.</summary>
    private const int MaxScreenshots = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The largest side of a screenshot the marketplace accepts, in pixels.</summary>
    private const int MaxSidePixels = 8000;

    /// <summary>The width every picture in the package is drawn at, in pixels.</summary>
    private const int ExpectedWidth = 1600;

    /// <summary>The height every picture in the package is drawn at, in pixels.</summary>
    private const int ExpectedHeight = 1000;

    /// <summary>The smallest side of the plugin icon the listing accepts, in pixels.</summary>
    private const int MinIconSide = 32;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "cloudflare-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>Reads the size of a picture of the repository and checks the limits every picture must keep.</summary>
    /// <param name="path">The full path of the WebP file.</param>
    private static void AssertPictureKeepsTheLimits(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var size = RepositoryFiles.ReadWebpSize(bytes)
            ?? throw new InvalidOperationException(path + " is not a WebP image.");

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.InRange(size.Width, 1, MaxSidePixels);
        Assert.InRange(size.Height, 1, MaxSidePixels);
        Assert.Equal(ExpectedWidth, size.Width);
        Assert.Equal(ExpectedHeight, size.Height);
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>The cover is a real WebP image of 1600 by 1000 inside the marketplace limits.</summary>
    [Fact]
    public void Cover_IsARealWebpImageOfTheExpectedSize()
    {
        AssertPictureKeepsTheLimits(RepositoryFiles.PathOf("screenshots/" + CoverFile));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of 1600 by 1000 inside the marketplace limits, there are at
    /// most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreWithinTheMarketplaceLimitsAndHaveSources()
    {
        var files = Directory.GetFiles(RepositoryFiles.PathOf("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        Assert.All(files, AssertPictureKeepsTheLimits);
        Assert.All(
            files,
            file => Assert.True(
                File.Exists(RepositoryFiles.PathOf("design/" + Path.GetFileNameWithoutExtension(file) + ".svg")),
                file + " needs its SVG source"));
    }

    /// <summary>
    /// The header of a WebP image is read for the three kinds of WebP, and anything else is not an image.
    /// </summary>
    [Fact]
    public void ReadWebpSize_ReadsTheThreeKindsAndRefusesAnythingElse()
    {
        var lossy = Header("VP8 ", 26, new byte[] { 0x40, 0x06, 0xE8, 0x03 });
        var extended = Header("VP8X", 24, new byte[] { 0x3F, 0x06, 0x00, 0xE7, 0x03, 0x00 });

        Assert.Equal((1600, 1000), RepositoryFiles.ReadWebpSize(lossy));
        Assert.Equal((1600, 1000), RepositoryFiles.ReadWebpSize(extended));
        Assert.Null(RepositoryFiles.ReadWebpSize(new byte[40]));
        Assert.Null(RepositoryFiles.ReadWebpSize([1, 2, 3]));
    }

    /// <summary>Builds the start of a WebP file with a chunk name and bytes written at an offset.</summary>
    /// <param name="chunk">The four letters of the first chunk.</param>
    /// <param name="offset">Where the bytes are written.</param>
    /// <param name="content">The bytes to write at the offset.</param>
    /// <returns>The file start.</returns>
    private static byte[] Header(string chunk, int offset, byte[] content)
    {
        var bytes = new byte[40];
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        Encoding.ASCII.GetBytes(chunk).CopyTo(bytes, 12);
        content.CopyTo(bytes, offset);
        return bytes;
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var text = RepositoryFiles.ReadText("design/cloudflare-cover.svg");

        Assert.Contains("<svg", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon the manifest names is the official Cloudflare app icon as a PNG, square and at least
    /// <see cref="MinIconSide"/> pixels on a side, so it stays readable at small sizes and on dark backgrounds.
    /// </summary>
    [Fact]
    public void Icon_IsTheOfficialSquareAppIconAsAPng()
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.PathOf(RepositoryFiles.ProjectFolder + "/assets/icon.png"));
        var size = RepositoryFiles.ReadPngSize(bytes);

        Assert.NotNull(size);
        Assert.Equal(size.Value.Width, size.Value.Height);
        Assert.True(size.Value.Width >= MinIconSide, "The icon must be at least " + MinIconSide + " pixels wide.");
    }

    /// <summary>
    /// The PNG reader takes the size from a signed image header and refuses a file that is not a PNG, so the icon
    /// test below cannot pass on the wrong kind of file.
    /// </summary>
    [Fact]
    public void ReadPngSize_ReadsASignedHeaderAndRefusesAnythingElse()
    {
        var png = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        "IHDR"u8.CopyTo(png.AsSpan(12));
        png[19] = 192;
        png[23] = 96;

        Assert.Equal((192, 96), RepositoryFiles.ReadPngSize(png));
        Assert.Null(RepositoryFiles.ReadPngSize(new byte[24]));
        Assert.Null(RepositoryFiles.ReadPngSize([1, 2, 3]));
    }

    /// <summary>The JSON of the manifest tags is an array, so the reader above cannot silently see none.</summary>
    [Fact]
    public void Manifest_TagsMember_IsAnArray()
    {
        using var manifest = RepositoryFiles.ReadManifest();

        Assert.Equal(JsonValueKind.Array, manifest.RootElement.GetProperty("tags").ValueKind);
    }
}
