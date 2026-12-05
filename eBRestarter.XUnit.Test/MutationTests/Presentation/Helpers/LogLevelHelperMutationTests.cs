using Microsoft.Extensions.Logging;
using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class LogLevelHelperMutationTests
{
    [Theory]
    [InlineData("Verbose", LogLevel.Trace)]
    [InlineData("Trace", LogLevel.Trace)]
    [InlineData("Debug", LogLevel.Debug)]
    [InlineData("Information", LogLevel.Information)]
    [InlineData("Warning", LogLevel.Warning)]
    [InlineData("Error", LogLevel.Error)]
    [InlineData("Fatal", LogLevel.Critical)]
    [InlineData("Critical", LogLevel.Critical)]
    public void ParseMinimumLevel_ShouldAcceptTheSerilogAndTheMicrosoftNames(string configuredValue, LogLevel expected)
    {
        LogLevelHelper.ParseMinimumLevel(configuredValue).ShouldBe(expected);
    }

    [Theory]
    [InlineData("warning", LogLevel.Warning)]
    [InlineData("  ERROR ", LogLevel.Error)]
    public void ParseMinimumLevel_ShouldIgnoreCaseAndSurroundingSpaces(string configuredValue, LogLevel expected)
    {
        LogLevelHelper.ParseMinimumLevel(configuredValue).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Loud")]
    [InlineData("None")]
    // Numbers were read as enum values: "6" let Serilog write nothing at all.
    [InlineData("6")]
    [InlineData("2")]
    public void ParseMinimumLevel_ShouldFallBackToInformation_ForAMissingOrUnknownValue(string? configuredValue)
    {
        LogLevelHelper.ParseMinimumLevel(configuredValue).ShouldBe(LogLevel.Information);
    }
}
