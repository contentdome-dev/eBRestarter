using Shouldly;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Domain;

[Trait("Category", "Mutation")]
public sealed class GeneralSettingsMutationTests
{
    private const string ApiKey = "secret-api-key";

    [Fact]
    public void Constructor_ShouldUseTheLightThemeWithoutCredentials()
    {
        var settings = new GeneralSettings();

        settings.Theme.ShouldBe("Light");
        settings.ApiUsername.ShouldBe(string.Empty);
        settings.ApiKey.ShouldBe(string.Empty);
        settings.HasApiCredentials.ShouldBeFalse();
    }

    [Theory]
    [InlineData("user", ApiKey, true)]
    [InlineData("user", "", false)]
    [InlineData("user", "  ", false)]
    [InlineData("", ApiKey, false)]
    [InlineData("  ", ApiKey, false)]
    public void HasApiCredentials_ShouldRequireUsernameAndKey(string username, string apiKey, bool expected)
    {
        new GeneralSettings().WithApiCredentials(username, apiKey).HasApiCredentials.ShouldBe(expected);
    }

    [Fact]
    public void WithoutApiCredentials_ShouldClearUsernameAndKey()
    {
        var settings = new GeneralSettings().WithApiCredentials("user", ApiKey).WithoutApiCredentials();

        settings.ShouldBe(new GeneralSettings());
    }

    [Fact]
    public void ToString_ShouldListTheSettingsButNotTheApiKey()
    {
        var settings = new GeneralSettings { Language = 1, StartWithWindows = true }.WithApiCredentials("user", ApiKey);

        var text = settings.ToString();

        text.ShouldBe("GeneralSettings { Theme = Light, Language = 1, StartWithWindows = True, StartRestarterWithProgramStart = False, HasApiCredentials = True }");
        text.ShouldNotContain(ApiKey);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    [InlineData(-1, 0)]
    public void Normalize_ShouldReplaceAnUnknownLanguageWithGerman(int language, int expected)
    {
        var settings = new GeneralSettings { Language = language, ApiUsername = "user", ApiKey = "key" };

        var normalized = settings.Normalize();

        normalized.ShouldBe(settings with { Language = expected });
    }

    [Fact]
    public void Normalize_ShouldReturnTheSameSettings_WhenTheLanguageIsKnown()
    {
        var settings = new GeneralSettings { Language = GeneralSettings.EnglishLanguageIndex };

        settings.Normalize().ShouldBeSameAs(settings);
    }
}
