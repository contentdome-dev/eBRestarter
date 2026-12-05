using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class AppThemeHelperMutationTests
{
    [Theory]
    [InlineData("Dark", "Dark")]
    [InlineData("Light", "Light")]
    [InlineData(null, "Light")]
    [InlineData("", "Light")]
    [InlineData(" ", " ")]
    public void SelectStartupThemeName_ShouldUseTheSavedTheme_OrTheLightThemeWhenNoneIsSaved(string? savedThemeName, string expected)
    {
        AppThemeHelper.SelectStartupThemeName(savedThemeName).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Dark", AppTheme.Dark)]
    [InlineData("dark", AppTheme.Dark)]
    [InlineData("LIGHT", AppTheme.Light)]
    [InlineData("Blue", AppTheme.Light)]
    // "Default" followed Windows while the charts stayed light, and numbers were read as enum values.
    [InlineData("Default", AppTheme.Light)]
    [InlineData("1", AppTheme.Light)]
    [InlineData("2", AppTheme.Light)]
    public void ParseThemeName_ShouldReadTheNameWithoutRegardToCase_AndFallBackToLight(string themeName, AppTheme expected)
    {
        AppThemeHelper.ParseThemeName(themeName).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ParseThemeName_ShouldRejectABlankName(string? themeName)
    {
        Should.Throw<ArgumentException>(() => AppThemeHelper.ParseThemeName(themeName!)).ParamName.ShouldBe("themeName");
    }
}
