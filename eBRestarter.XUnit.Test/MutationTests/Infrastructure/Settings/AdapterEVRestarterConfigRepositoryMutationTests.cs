using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;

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

        var exception = Should.Throw<InvalidOperationException>(() => CreateSut().SaveConfig(new AppConfig()));

        exception.Message.ShouldContain(ConfigPath);
        exception.InnerException.ShouldBeOfType(exceptionType);
    }

    [Fact]
    public void LoadConfig_ShouldReplaceAMissingUsernameWithAnEmptyOne()
    {
        GivenFile(ConfigPath, """{ "Username": null, "Browser": null, "Settings": null, "Computer": null }""");

        var config = CreateSut().LoadConfig();

        config.ShouldBe(new AppConfig());
    }

    [Fact]
    public void LoadConfig_ShouldRestoreAndRewriteTheBackup_WhenTheFileIsMissing()
    {
        GivenFile(BackupPath, """{ "Username": "FromBackup" }""");

        var config = CreateSut().LoadConfig();

        config.Username.ShouldBe("FromBackup");
        _fileSystem.Received(1).WriteAllTextAtomic(ConfigPath, Arg.Is<string>(json => json.Contains("FromBackup")), BackupPath);
    }

    [Fact]
    public void LoadConfig_ShouldMoveACorruptFileAsideWithATimestamp()
    {
        GivenFile(ConfigPath, "not json");

        var config = CreateSut().LoadConfig();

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

        var config = CreateSut().LoadConfig();

        config.Username.ShouldBe("FromBackup");
    }

    private AdapterEVRestarterConfigRepository CreateSut() =>
        new(_pathProvider, _fileSystem, _timeProvider, NullLogger<AdapterEVRestarterConfigRepository>.Instance);

    private void GivenFile(string path, string content)
    {
        _fileSystem.FileExists(path).Returns(true);
        _fileSystem.ReadAllText(path).Returns(content);
    }
}
