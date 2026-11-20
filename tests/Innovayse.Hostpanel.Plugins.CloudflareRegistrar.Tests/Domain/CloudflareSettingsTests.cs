using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Domain;
using Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Domain;

/// <summary>The saved settings become the connection the host would have handed over.</summary>
public sealed class CloudflareSettingsTests
{
    /// <summary>Builds a reader over a few saved settings.</summary>
    /// <param name="saved">The saved settings by key.</param>
    /// <returns>A reader that answers null for a setting that is not saved.</returns>
    private static Func<string, string?> Reader(Dictionary<string, string> saved)
    {
        return key => saved.GetValueOrDefault(key);
    }

    /// <summary>The account, the token and the switch are read from their own keys, and nothing else is set.</summary>
    [Fact]
    public void ToConnection_SavedSettings_FillsTheConnection()
    {
        var connection = CloudflareSettings.ToConnection(Reader(new Dictionary<string, string>
        {
            [CloudflareSettings.AccountIdKey] = "account-1",
            [CloudflareSettings.ApiTokenKey] = "token-1",
            [CloudflareSettings.TestModeKey] = "true",
        }));

        Assert.Equal("account-1", connection.AccountName);
        Assert.Equal("token-1", connection.ApiKey);
        Assert.True(connection.TestMode);
        Assert.Null(connection.ApiUrl);
        Assert.Null(connection.ClientIp);
    }

    /// <summary>A setting that is not saved is null, and the sandbox is off.</summary>
    [Fact]
    public void ToConnection_NothingSaved_IsEmptyAndLive()
    {
        var connection = CloudflareSettings.ToConnection(Reader(new Dictionary<string, string>()));

        Assert.Null(connection.AccountName);
        Assert.Null(connection.ApiKey);
        Assert.False(connection.TestMode);
    }

    /// <summary>The switch is on for the word true in any case, and off for every other text.</summary>
    /// <param name="text">What the switch holds.</param>
    /// <param name="expected">Whether the sandbox is chosen.</param>
    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("false", false)]
    [InlineData("1", false)]
    [InlineData("", false)]
    public void ToConnection_SwitchText_IsReadByTheWordTrueOnly(string text, bool expected)
    {
        var connection = CloudflareSettings.ToConnection(
            Reader(new Dictionary<string, string> { [CloudflareSettings.TestModeKey] = text }));

        Assert.Equal(expected, connection.TestMode);
    }

    /// <summary>The three keys are the ones the manifest declares, so the host and the plugin agree.</summary>
    [Fact]
    public void Keys_AreTheSettingKeysOfTheManifest()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        var keys = manifest.RootElement.GetProperty("settings")
            .EnumerateArray()
            .Select(setting => setting.GetProperty("key").GetString())
            .ToList();

        Assert.Equal(
            new string?[]
            {
                CloudflareSettings.AccountIdKey,
                CloudflareSettings.ApiTokenKey,
                CloudflareSettings.TestModeKey,
            },
            keys);
    }
}
