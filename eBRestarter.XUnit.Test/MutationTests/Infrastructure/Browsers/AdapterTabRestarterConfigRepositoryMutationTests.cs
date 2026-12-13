using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// The file system is a substitute; no file is read or written.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterTabRestarterConfigRepositoryMutationTests
{
    private const string ConfigPath = @"C:\Extension\tab_restarter_config.json";
    private const string ExtensionFolder = @"C:\Extension";
    private const string ValidJson = """{ "LANGUAGE": "EN", "ZIEL_URL": "https://www.ebesucher.de/surfbar/surfer", "WARTEZEIT_MS": 90000 }""";

    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly FakeLogger<AdapterTabRestarterConfigRepository> _logger = new();
    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider = Substitute.For<IOutboundPortBrowserExtensionPathProvider>();

    public AdapterTabRestarterConfigRepositoryMutationTests()
    {
        _pathProvider.RetrieveExtensionFolderPath().Returns(ExtensionFolder);
        _fileSystem.CombinePaths(Arg.Any<string[]>()).Returns(call => string.Join('\\', call.Arg<string[]>()));
    }

    [Fact]
    public void Load_ShouldReturnNull_WhenTheFileDoesNotExist()
    {
        _fileSystem.ReadAllText(ConfigPath).Returns(ValidJson);

        CreateSut().Load().ShouldBeNull();
    }

    [Fact]
    public void Load_ShouldReadTheSettingsOfTheExtension()
    {
        GivenConfigFile(ValidJson);

        TabRestarterSettings? settings = CreateSut().Load();

        settings.ShouldBe(new TabRestarterSettings(TabRestarterLanguage.English, "https://www.ebesucher.de/surfbar/surfer", TimeSpan.FromSeconds(90)));
    }

    [Theory]
    [InlineData("EN", TabRestarterLanguage.English)]
    [InlineData("en", TabRestarterLanguage.English)]
    [InlineData("DE", TabRestarterLanguage.German)]
    [InlineData("FR", TabRestarterLanguage.German)]
    public void Load_ShouldMapTheLanguageCode(string code, TabRestarterLanguage expected)
    {
        GivenConfigFile($$"""{ "LANGUAGE": "{{code}}" }""");

        CreateSut().Load()!.Language.ShouldBe(expected);
    }

    [Fact]
    public void Load_ShouldReturnNull_WhenTheFileContainsNull()
    {
        GivenConfigFile("null");

        CreateSut().Load().ShouldBeNull();
    }

    [Fact]
    public void Load_ShouldReturnNullAndWarn_WhenTheFileIsNoJson()
    {
        GivenConfigFile("{ not json");

        CreateSut().Load().ShouldBeNull();

        ShouldHaveWarnedAboutTheUnreadableFile(typeof(JsonException));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void Load_ShouldReturnNullAndWarn_WhenTheFileCannotBeRead(Type exceptionType)
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Throws((Exception)Activator.CreateInstance(exceptionType)!);

        CreateSut().Load().ShouldBeNull();

        ShouldHaveWarnedAboutTheUnreadableFile(exceptionType);
    }

    [Fact]
    public void Load_ShouldNotSwallowUnexpectedExceptions()
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Throws(new InvalidOperationException("unexpected"));

        Should.Throw<InvalidOperationException>(() => CreateSut().Load());
    }

    [Fact]
    public void Save_ShouldThrowArgumentNullException_WhenTheSettingsAreNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().Save(null!));
        _fileSystem.DidNotReceiveWithAnyArgs().WriteAllText(default!, default!);
    }

    [Theory]
    [InlineData(TabRestarterLanguage.English, "EN")]
    [InlineData(TabRestarterLanguage.German, "DE")]
    public void Save_ShouldWriteTheSettingsInTheFormatOfTheExtension(TabRestarterLanguage language, string expectedCode)
    {
        _fileSystem.DirectoryExists(ExtensionFolder).Returns(true);

        CreateSut().Save(new TabRestarterSettings(language, "https://www.ebesucher.de/surfbar/surfer", TimeSpan.FromSeconds(45)));

        using JsonDocument written = JsonDocument.Parse(WrittenJson());
        written.RootElement.GetProperty("LANGUAGE").GetString().ShouldBe(expectedCode);
        written.RootElement.GetProperty("ZIEL_URL").GetString().ShouldBe("https://www.ebesucher.de/surfbar/surfer");
        written.RootElement.GetProperty("WARTEZEIT_MS").GetInt32().ShouldBe(45000);
        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
    }

    [Fact]
    public void Save_ShouldWriteTheLongestWaitTime()
    {
        _fileSystem.DirectoryExists(ExtensionFolder).Returns(true);

        CreateSut().Save(new TabRestarterSettings(TabRestarterLanguage.German, "https://www.ebesucher.de/surfbar/surfer", TimeSpan.FromMinutes(TabRestarterSettings.MaximumWaitMinutes)));

        using JsonDocument written = JsonDocument.Parse(WrittenJson());
        written.RootElement.GetProperty("WARTEZEIT_MS").GetInt32().ShouldBe(2_147_460_000);
    }

    // 25 days are more milliseconds than the 32-bit number of the config file can hold.
    [Fact]
    public void Save_ShouldThrowOverflowException_WithoutWriting_WhenTheWaitTimeDoesNotFit()
    {
        _fileSystem.DirectoryExists(ExtensionFolder).Returns(true);

        Should.Throw<OverflowException>(() =>
            CreateSut().Save(new TabRestarterSettings(TabRestarterLanguage.German, "https://www.ebesucher.de/surfbar/surfer", TimeSpan.FromDays(25))));

        _fileSystem.DidNotReceiveWithAnyArgs().WriteAllText(default!, default!);
    }

    [Fact]
    public void Save_ShouldCreateTheExtensionFolder_WhenItIsMissing()
    {
        CreateSut().Save(new TabRestarterSettings(TabRestarterLanguage.German, "https://www.ebesucher.de/surfbar/surfer", TimeSpan.FromMinutes(3)));

        _fileSystem.Received(1).CreateDirectory(ExtensionFolder);
        _fileSystem.Received(1).WriteAllText(ConfigPath, Arg.Any<string>());
    }

    private AdapterTabRestarterConfigRepository CreateSut() => new(_pathProvider, _fileSystem, _logger);

    private void ShouldHaveWarnedAboutTheUnreadableFile(Type exceptionType)
    {
        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.UserInterface.ExtensionConfigReadFailed);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Exception.ShouldBeAssignableTo(exceptionType);
    }

    private void GivenConfigFile(string json)
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Returns(json);
    }

    private string WrittenJson()
    {
        NSubstitute.Core.ICall call = _fileSystem.ReceivedCalls().Single(received => received.GetMethodInfo().Name == nameof(IOutboundPortFileSystem.WriteAllText));
        call.GetArguments()[0].ShouldBe(ConfigPath);

        return (string)call.GetArguments()[1]!;
    }
}
