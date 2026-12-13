using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Settings;

/// <summary>
/// The file system is a substitute, so the real configuration of the application is never touched.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterEVRestarterConfigRepositoryMutationTests
{
    private const string BackupPath = ConfigPath + ".bak";
    private const string ConfigDirectory = @"C:\FakeAppData\eBRestarter";
    private const string ConfigPath = ConfigDirectory + @"\eBRestarterConfig.json";

    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly IOutboundPortOsAppPathProvider _pathProvider = Substitute.For<IOutboundPortOsAppPathProvider>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 3, 15, 14, 25, 0, TimeSpan.Zero));

    public AdapterEVRestarterConfigRepositoryMutationTests()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.Utc);
        _pathProvider.RetrieveConfigFilePath().Returns(ConfigPath);
        _fileSystem.GetDirectoryName(ConfigPath).Returns(ConfigDirectory);
    }

    [Fact]
    public void SaveConfig_ShouldThrowArgumentNullException_WhenTheConfigIsNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().SaveConfig(null!));
        _fileSystem.DidNotReceiveWithAnyArgs().WriteAllTextAtomic(default!, default!, default!);
    }

    [Fact]
    public void SaveConfig_ShouldCreateTheFolder_WhenItIsMissing()
    {
        CreateSut().SaveConfig(new AppConfig());

        _fileSystem.Received(1).CreateDirectory(ConfigDirectory);
        _fileSystem.Received(1).WriteAllTextAtomic(ConfigPath, Arg.Any<string>(), BackupPath);
    }

    [Fact]
    public void SaveConfig_ShouldNotCreateTheFolder_WhenItExists()
    {
        _fileSystem.DirectoryExists(ConfigDirectory).Returns(true);

        CreateSut().SaveConfig(new AppConfig());

        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
        _fileSystem.Received(1).WriteAllTextAtomic(ConfigPath, Arg.Any<string>(), BackupPath);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SaveConfig_ShouldNotCreateAFolder_WhenThePathHasNoFolder(string? directory)
    {
        _fileSystem.GetDirectoryName(ConfigPath).Returns(directory);

        CreateSut().SaveConfig(new AppConfig());

        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
        _fileSystem.Received(1).WriteAllTextAtomic(ConfigPath, Arg.Any<string>(), BackupPath);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void SaveConfig_ShouldNameTheFile_WhenTheWriteFails(Type exceptionType)
    {
        _fileSystem.When(fileSystem => fileSystem.WriteAllTextAtomic(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()))
            .Throw((Exception)Activator.CreateInstance(exceptionType)!);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().SaveConfig(new AppConfig()));

        exception.Message.ShouldContain(ConfigPath);
        exception.InnerException.ShouldBeOfType(exceptionType);
    }

    [Fact]
    public void LoadConfig_ShouldReplaceAMissingUsernameWithAnEmptyOne()
    {
        GivenFile(ConfigPath, """{ "Username": null, "Browser": null, "Settings": null, "Computer": null }""");

        AppConfig config = CreateSut().LoadConfig();

        config.ShouldBe(new AppConfig());
    }

    [Fact]
    public void LoadConfig_ShouldMoveEditedValuesIntoTheOfferedRanges()
    {
        GivenFile(ConfigPath, """
            {
              "Browser": { "Selected": "Brave", "RuntimeHours": 99, "RuntimePauseSeconds": 5, "DeleteBrowserCacheIntervalDays": 2 },
              "Settings": { "Language": 7 },
              "Computer": { "ComputerRestartIntervalDays": 30, "RestartClockTime": 24 }
            }
            """);

        AppConfig config = CreateSut().LoadConfig();

        config.Browser.ShouldBe(new BrowserSettings { Selected = "Brave", RuntimeHours = 12, RuntimePauseSeconds = 20, DeleteBrowserCacheIntervalDays = 3 });
        config.Settings.Language.ShouldBe(GeneralSettings.GermanLanguageIndex);
        config.Computer.ShouldBe(new ComputerRestartSettings { ComputerRestartIntervalDays = 14, RestartClockTime = 23 });
    }

    [Fact]
    public void LoadConfig_ShouldRestoreAndRewriteTheBackup_WhenTheFileIsMissing()
    {
        GivenFile(BackupPath, """{ "Username": "FromBackup" }""");

        AppConfig config = CreateSut().LoadConfig();

        config.Username.ShouldBe("FromBackup");
        _fileSystem.Received(1).WriteAllTextAtomic(ConfigPath, Arg.Is<string>(json => json.Contains("FromBackup")), BackupPath);
    }

    [Fact]
    public void LoadConfig_ShouldMoveACorruptFileAsideWithATimestamp()
    {
        GivenFile(ConfigPath, "not json");

        AppConfig config = CreateSut().LoadConfig();

        config.ShouldBe(new AppConfig());
        _fileSystem.Received(1).MoveFile(ConfigPath, ConfigPath + ".corrupt-20260315-142500", true);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void LoadConfig_ShouldStillRecover_WhenTheCorruptFileCannotBeMovedAside(Type exceptionType)
    {
        GivenFile(ConfigPath, "not json");
        GivenFile(BackupPath, """{ "Username": "FromBackup" }""");
        _fileSystem.When(fileSystem => fileSystem.MoveFile(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()))
            .Throw((Exception)Activator.CreateInstance(exceptionType)!);

        AppConfig config = CreateSut().LoadConfig();

        config.Username.ShouldBe("FromBackup");
    }

    private AdapterEVRestarterConfigRepository CreateSut() =>
        new(_pathProvider, _fileSystem, _timeProvider, NullLogger<AdapterEVRestarterConfigRepository>.Instance);

    private void GivenFile(string path, string content)
    {
        _fileSystem.FileExists(path).Returns(true);
        _fileSystem.ReadAllText(path).Returns(content);
    }

    [Fact]
    public void LoadConfig_ShouldReadTheFileAgain_WhenAnotherProgramHoldsItForAMoment()
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Returns(
            _ => throw new IOException("The file is in use."),
            _ => """{ "Username": "AfterTheLock" }""");

        AppConfig config = CreateSut().LoadConfig();

        config.Username.ShouldBe("AfterTheLock");
        _fileSystem.Received(2).ReadAllText(ConfigPath);
        _fileSystem.DidNotReceiveWithAnyArgs().MoveFile(default!, default!, default);
    }

    [Fact]
    public void LoadConfig_ShouldWaitBrieflyBeforeReadingTheFileAgain()
    {
        long firstAttempt = 0;
        long secondAttempt = 0;
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Returns(
            _ =>
            {
                firstAttempt = Stopwatch.GetTimestamp();
                throw new IOException("The file is in use.");
            },
            _ =>
            {
                secondAttempt = Stopwatch.GetTimestamp();
                return """{ "Username": "AfterTheLock" }""";
            });

        CreateSut().LoadConfig();

        // 100 ms; Windows may end a wait up to one tick of its clock (about 16 ms) early.
        Stopwatch.GetElapsedTime(firstAttempt, secondAttempt).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(80));
    }

    [Fact]
    public void LoadConfig_ShouldGiveUpAfterThreeAttempts_WithoutReplacingTheSettings()
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Returns(_ => throw new IOException("The file is in use."));

        Should.Throw<IOException>(() => CreateSut().LoadConfig());

        _fileSystem.Received(3).ReadAllText(ConfigPath);
        _fileSystem.DidNotReceiveWithAnyArgs().WriteAllTextAtomic(default!, default!, default!);
        _fileSystem.DidNotReceiveWithAnyArgs().MoveFile(default!, default!, default);
    }

    [Fact]
    public void LoadConfig_ShouldNotWait_WhenTheFileIsGone()
    {
        _fileSystem.FileExists(ConfigPath).Returns(true);
        _fileSystem.ReadAllText(ConfigPath).Returns(_ => throw new FileNotFoundException("gone"));

        Should.Throw<FileNotFoundException>(() => CreateSut().LoadConfig());

        _fileSystem.Received(1).ReadAllText(ConfigPath);
    }
}
