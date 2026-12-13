using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.IntegrationTests.Infrastructure.Settings;

/// <summary>
/// Runs against the real file system in a temporary folder, because atomic replace and backup are file system behavior.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AdapterEVRestarterConfigRepositoryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eB_Config_Test_{Guid.NewGuid():N}");
    private readonly string _configPath;
    private readonly AdapterEVRestarterConfigRepository _sut;

    public AdapterEVRestarterConfigRepositoryTests()
    {
        Directory.CreateDirectory(_directory);
        _configPath = Path.Combine(_directory, "eBRestarterConfig.json");

        IOutboundPortOsAppPathProvider paths = Substitute.For<IOutboundPortOsAppPathProvider>();
        paths.RetrieveConfigFilePath().Returns(_configPath);

        _sut = new AdapterEVRestarterConfigRepository(paths, new AdapterWindowsFileSystem(), TimeProvider.System, NullLogger<AdapterEVRestarterConfigRepository>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void LoadConfig_ShouldCreateDefaults_WhenNoFileExists()
    {
        AppConfig config = _sut.LoadConfig();

        config.ShouldBe(new AppConfig());
        File.Exists(_configPath).ShouldBeTrue();
    }

    [Fact]
    public void SaveConfig_ShouldReplaceTheFileAndKeepThePreviousVersionAsBackup()
    {
        _sut.SaveConfig(new AppConfig { Username = "First" });
        _sut.SaveConfig(new AppConfig { Username = "Second" });

        _sut.LoadConfig().Username.ShouldBe("Second");
        File.ReadAllText(_configPath + ".bak").ShouldContain("First");
        File.Exists(_configPath + ".tmp").ShouldBeFalse();
    }

    [Fact]
    public void LoadConfig_ShouldRestoreTheBackup_WhenTheFileIsCorrupted()
    {
        _sut.SaveConfig(new AppConfig { Username = "Good" });
        _sut.SaveConfig(new AppConfig { Username = "AlsoGood" });
        File.WriteAllText(_configPath, "{ \"Username\": \"Trunc");

        AppConfig config = _sut.LoadConfig();

        config.Username.ShouldBe("Good");
        Directory.GetFiles(_directory, "eBRestarterConfig.json.corrupt-*").ShouldHaveSingleItem();
        _sut.LoadConfig().Username.ShouldBe("Good");
    }

    [Fact]
    public void LoadConfig_ShouldFallBackToDefaults_WhenFileAndBackupAreCorrupted()
    {
        File.WriteAllText(_configPath, "not json");
        File.WriteAllText(_configPath + ".bak", "not json either");

        AppConfig config = _sut.LoadConfig();

        config.ShouldBe(new AppConfig());
    }

    [Fact]
    public void LoadConfig_ShouldReadFilesWrittenByThePreviousVersion()
    {
        File.WriteAllText(_configPath, """
            {
              "Username": "SurfUser",
              "Browser": {
                "StartBrowserWithProgrammStart": false,
                "CheckBrowserAliveRoutine": true,
                "Selected": "Firefox",
                "RuntimeHours": 5,
                "RuntimePauseSeconds": 33,
                "DeleteBrowserCacheIntervalDays": 7,
                "NextBrowserDeleteCacheDate": "2026-12-05T00:00:00"
              },
              "Settings": {
                "Theme": "Light",
                "Language": 1,
                "StartWithWindows": true,
                "StartRestarterWithProgramStart": false,
                "ApiUsername": "api",
                "ApiKey": "cipher"
              },
              "Computer": {
                "NextRestartDate": "2026-11-29T01:00:00",
                "ComputerRestartIntervalDays": 1,
                "RestartClockTime": 1
              }
            }
            """);

        AppConfig config = _sut.LoadConfig();

        config.Username.ShouldBe("SurfUser");
        config.Browser.Selected.ShouldBe("Firefox");
        config.Browser.RuntimeHours.ShouldBe(5);
        config.Browser.CheckBrowserAliveRoutine.ShouldBeTrue();
        config.Browser.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2026, 12, 5));
        config.Settings.Language.ShouldBe(1);
        config.Settings.ApiKey.ShouldBe("cipher");
        config.Computer.NextRestartDate.ShouldBe(new DateTime(2026, 11, 29, 1, 0, 0));
        config.Computer.ComputerRestartIntervalDays.ShouldBe(1);
    }

    [Fact]
    public void SaveConfig_ShouldThrowInvalidOperationException_WhenTheWriteFails()
    {
        IOutboundPortFileSystem fileSystem = Substitute.For<IOutboundPortFileSystem>();
        fileSystem.When(fs => fs.WriteAllTextAtomic(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())).Throw(new IOException("disk full"));
        IOutboundPortOsAppPathProvider paths = Substitute.For<IOutboundPortOsAppPathProvider>();
        paths.RetrieveConfigFilePath().Returns(_configPath);
        AdapterEVRestarterConfigRepository sut = new(paths, fileSystem, TimeProvider.System, NullLogger<AdapterEVRestarterConfigRepository>.Instance);

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => sut.SaveConfig(new AppConfig()));

        exception.InnerException.ShouldBeOfType<IOException>();
    }
}
