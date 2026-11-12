using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests;

/// <summary>
/// The plugin belongs to Innovayse: the build properties, the licence and the manifest say so and agree.
/// </summary>
public sealed class OwnershipTests
{
    /// <summary>
    /// The build properties name Innovayse as the company, the author and the holder of the copyright.
    /// </summary>
    [Fact]
    public void BuildProperties_NameInnovayseAsTheOwner()
    {
        var props = RepositoryFiles.ReadText("Directory.Build.props");

        Assert.Contains("<Company>Innovayse</Company>", props, StringComparison.Ordinal);
        Assert.Contains("<Authors>Innovayse</Authors>", props, StringComparison.Ordinal);
        Assert.Contains("<Copyright>Copyright (c) 2026 Innovayse</Copyright>", props, StringComparison.Ordinal);
        Assert.Contains(
            "<RepositoryUrl>https://github.com/innovayse/hostpanel-cloudflareregistrar</RepositoryUrl>",
            props,
            StringComparison.Ordinal);
    }

    /// <summary>The licence is the proprietary one and reserves every right to Innovayse.</summary>
    [Fact]
    public void Licence_IsProprietaryAndBelongsToInnovayse()
    {
        var licence = RepositoryFiles.ReadText("LICENSE");

        Assert.StartsWith("Copyright (c) 2026 Innovayse. All rights reserved.", licence, StringComparison.Ordinal);
        Assert.Contains("proprietary property of Innovayse", licence, StringComparison.Ordinal);
    }

    /// <summary>The readme names Innovayse as the owner and the publisher, and the manifest as the author.</summary>
    [Fact]
    public void Readme_NamesInnovayseAsTheOwnerAndPublisher()
    {
        var readme = RepositoryFiles.ReadText("README.md");
        using var manifest = RepositoryFiles.ReadManifest();

        Assert.Contains("Owned and published by Innovayse", readme, StringComparison.Ordinal);
        Assert.Contains("Copyright (c) 2026 Innovayse", readme, StringComparison.Ordinal);
        Assert.Equal("Innovayse", manifest.RootElement.GetProperty("author").GetString());
    }

    /// <summary>
    /// The packages and their audit come from the public feed alone; a commented line does not count.
    /// </summary>
    [Fact]
    public void NuGetConfig_UsesOnlyThePublicFeed()
    {
        var text = RepositoryFiles.ReadText("nuget.config");
        var config = Regex.Replace(text, "<!--.*?-->", string.Empty, RegexOptions.Singleline);

        var sources = Regex.Matches(config, "<add key=\"([^\"]+)\" value=\"([^\"]+)\"")
            .Select(match => match.Groups[2].Value);

        Assert.Equal(new[] { "https://api.nuget.org/v3/index.json", "https://api.nuget.org/v3/index.json" }, sources);
        Assert.Contains("<clear />", config, StringComparison.Ordinal);
    }
}
