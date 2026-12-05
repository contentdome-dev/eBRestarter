using Shouldly;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Common;

[Trait("Category", "Mutation")]
public sealed class LogRedactionProfilePathMutationTests
{
    private const string Profile = @"C:\Users\Sample";

    [Theory]
    [InlineData(@"Saved to C:\Users\Sample\AppData\config.json.", @"Saved to %USERPROFILE%\AppData\config.json.")]
    [InlineData(@"Saved to c:\users\SAMPLE\AppData\config.json.", @"Saved to %USERPROFILE%\AppData\config.json.")]
    [InlineData(@"{""Path"": ""C:\\Users\\Sample\\AppData\\config.json""}", @"{""Path"": ""%USERPROFILE%\\AppData\\config.json""}")]
    [InlineData(@"Folder C:\Users\Sample", "Folder %USERPROFILE%")]
    [InlineData(@"C:\Users\Sample\a and C:\Users\Sample\b", @"%USERPROFILE%\a and %USERPROFILE%\b")]
    [InlineData(@"'C:\Users\Sample'", "'%USERPROFILE%'")]
    public void MaskUserProfilePath_ShouldReplaceTheProfileFolder(string text, string expected)
    {
        LogRedaction.MaskUserProfilePath(text, Profile).ShouldBe(expected);
    }

    [Theory]
    [InlineData(@"C:\Users\SampleUser\AppData")]
    [InlineData(@"C:\Users\Sample.Other\AppData")]
    [InlineData(@"C:\Users\Sample-2\AppData")]
    [InlineData(@"C:\Users\Sample_x\AppData")]
    [InlineData("Nothing to mask here.")]
    public void MaskUserProfilePath_ShouldKeepOtherFolders(string text)
    {
        LogRedaction.MaskUserProfilePath(text, Profile).ShouldBe(text);
    }

    [Fact]
    public void MaskUserProfilePath_ShouldReplaceAWholeFolderAfterALongerOne()
    {
        LogRedaction.MaskUserProfilePath(@"C:\Users\SampleUser\x C:\Users\Sample\y", Profile)
            .ShouldBe(@"C:\Users\SampleUser\x %USERPROFILE%\y");
    }

    [Theory]
    [InlineData(@"C:\Users\Sample\")]
    [InlineData("C:/Users/Sample/")]
    public void MaskUserProfilePath_ShouldIgnoreATrailingSeparatorOfTheProfile(string profile)
    {
        string text = profile.StartsWith("C:/", StringComparison.Ordinal) ? "C:/Users/Sample/AppData" : @"C:\Users\Sample\AppData";

        LogRedaction.MaskUserProfilePath(text, profile).ShouldStartWith("%USERPROFILE%");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"\")]
    public void MaskUserProfilePath_ShouldKeepTheText_WhenThereIsNoProfile(string? profile)
    {
        LogRedaction.MaskUserProfilePath(@"C:\Users\Sample\AppData", profile).ShouldBe(@"C:\Users\Sample\AppData");
    }

    [Fact]
    public void MaskUserProfilePath_ShouldRejectAMissingText()
    {
        Should.Throw<ArgumentNullException>(() => LogRedaction.MaskUserProfilePath(null!, Profile));
    }
}
