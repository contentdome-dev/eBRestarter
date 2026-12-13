using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Update.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Update;

/// <summary>
/// Every port is a substitute: nothing is downloaded, started or deleted, and the GitHub API is never called.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterGitHubUpdateServiceMutationTests
{
    private const string FakeTempDirectory = @"C:\FakeTemp";
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/contentdome-dev/eBRestarter/releases/latest";
    private const int MaximumPayloadLength = 1024 * 1024;
    private const string SetupUrl = "https://github.com/contentdome-dev/eBRestarter/releases/download/v99.0.0/eBRestarter_Setup.exe";

    private const string DefaultAssets = $$"""[{ "name": "eBRestarter_Setup.exe", "browser_download_url": "{{SetupUrl}}" }]""";

    private static readonly string CurrentVersion =
        (Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(1, 0, 0)).ToString();

    private readonly IOutboundPortApplicationLifetime _applicationLifetime = Substitute.For<IOutboundPortApplicationLifetime>();
    private readonly IOutboundPortHttpDownload _download = Substitute.For<IOutboundPortHttpDownload>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly FakeLogger<AdapterGitHubUpdateService> _logger = new();
    private readonly IOutboundPortOsProcessControl _processControl = Substitute.For<IOutboundPortOsProcessControl>();
    private readonly IRestClient _restClient = Substitute.For<IRestClient>();
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier = Substitute.For<IOutboundPortExecutableSignatureVerifier>();

    public AdapterGitHubUpdateServiceMutationTests()
    {
        _fileSystem.ResolveEnvironmentPath("TEMP").Returns(FakeTempDirectory);
        _fileSystem.CombinePaths(Arg.Any<string[]>()).Returns(call => string.Join('\\', call.Arg<string[]>()));
        _signatureVerifier.IsTrustedPublisher(Arg.Any<string>()).Returns(true);
    }

    public static TheoryData<string> ApprovedDownloadUrls => new()
    {
        "https://github.com/contentdome-dev/eBRestarter/releases/download/v2.0.0/setup.exe",
        "https://www.github.com/contentdome-dev/eBRestarter/releases/download/v2.0.0/setup.exe",
        "https://objects.githubusercontent.com/github-production-release-asset/setup.exe",
        "https://release-assets.githubusercontent.com/github-production-release-asset/setup.exe",
        "https://GITHUB.COM/contentdome-dev/eBRestarter/releases/download/v2.0.0/setup.exe",
    };

    public static TheoryData<string> RejectedDownloadUrls => new()
    {
        "http://github.com/contentdome-dev/eBRestarter/releases/download/v2.0.0/setup.exe",
        "ftp://github.com/setup.exe",
        "github.com/contentdome-dev/eBRestarter/releases/download/v2.0.0/setup.exe",
        "https://evil.example.com/setup.exe",
        "https://github.com.evil.example/setup.exe",
        "https://githubusercontent.com/setup.exe",
    };

    [Fact]
    public async Task CheckForUpdateAsync_ShouldQueryTheLatestReleaseOfTheRepository()
    {
        RespondWith(ReleaseJson());

        await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        await _restClient.Received(1).ExecuteGetAsync(
            Arg.Is<ApiRequest>(request => request.Url == LatestReleaseApiUrl),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportTheNewerRelease_WhenTheResponseIsValid()
    {
        RespondWith(ReleaseJson());

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.CheckFailed.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBe("99.0.0");
        result.DownloadUrl.ShouldBe(SetupUrl);
        result.Changelog.ShouldBe("Bug fixes");
        result.PublishedAt.ShouldBe(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));
    }

    // No connection, a server error or a rate limit say nothing about the version: the check failed.
    [Theory]
    [InlineData(ApiErrorKind.ConnectionFailed, null)]
    [InlineData(ApiErrorKind.UnexpectedError, null)]
    [InlineData(ApiErrorKind.Timeout, null)]
    [InlineData(ApiErrorKind.RateLimited, HttpStatusCode.TooManyRequests)]
    [InlineData(ApiErrorKind.HttpError, HttpStatusCode.InternalServerError)]
    public async Task CheckForUpdateAsync_ShouldReportAFailedCheckAndWarn_WhenTheRequestFails(ApiErrorKind errorKind, HttpStatusCode? httpStatusCode)
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = false, ErrorKind = errorKind, HttpStatusCode = httpStatusCode, Content = ReleaseJson() });

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeTrue();
        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Update.UpdateCheckFailed);
        entry.Level.ShouldBe(LogLevel.Warning);
    }

    // GitHub answers 404 for releases/latest as long as the repository has no release.
    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdateWithoutAFailure_WhenTheRepositoryHasNoRelease()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = false, HttpStatusCode = HttpStatusCode.NotFound, ErrorKind = ApiErrorKind.HttpError, Content = "{}" });

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeFalse();
        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        _logger.Collector.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task CheckForUpdateAsync_ShouldReportAFailedCheck_WhenTheSuccessfulResponseHasNoContent(string? content)
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = true, HttpStatusCode = HttpStatusCode.OK, Content = content });

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeTrue();
        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldAcceptAPayload_WhenItHasExactlyTheMaximumLength()
    {
        RespondWith(ReleaseJsonOfLength(MaximumPayloadLength));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.LatestVersion.ShouldBe("99.0.0");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldRejectThePayload_WhenItExceedsTheMaximumLength()
    {
        RespondWith(ReleaseJsonOfLength(MaximumPayloadLength + 1));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeTrue();
        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldFallBackToVersionZero_WhenTheTagNameIsNull()
    {
        RespondWith(ReleaseJson(tagName: null));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe("0.0.0");
        result.CurrentVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheTagIsNotAVersion()
    {
        RespondWith(ReleaseJson(tagName: "vNext"));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.CheckFailed.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheLatestReleaseEqualsTheCurrentVersion()
    {
        RespondWith(ReleaseJson(tagName: "v" + CurrentVersion));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheLatestReleaseIsOlder()
    {
        RespondWith(ReleaseJson(tagName: "v0.0.1"));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe("0.0.1");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldTakeTheFirstSetupProgram_AndSkipMsiPackages()
    {
        const string assets = """
            [
              { "name": "notes.txt", "browser_download_url": "https://github.com/notes.txt" },
              { "name": null, "browser_download_url": "https://github.com/unnamed.exe" },
              { "name": "eBRestarter.MSI", "browser_download_url": "https://github.com/eBRestarter.msi" },
              { "name": "eBRestarter.exe", "browser_download_url": "https://github.com/eBRestarter.exe" }
            ]
            """;
        RespondWith(ReleaseJson(assets: assets));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe("https://github.com/eBRestarter.exe", "an .msi package cannot be started as Setup program");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldAcceptAnExecutableAsset_WhenNoInstallerExists()
    {
        RespondWith(ReleaseJson(assets: """[{ "name": "readme.md", "browser_download_url": "https://github.com/readme.md" }, { "name": "Setup.EXE", "browser_download_url": "https://github.com/Setup.EXE" }]"""));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.DownloadUrl.ShouldBe("https://github.com/Setup.EXE");
    }

    [Theory]
    [InlineData("""{ "count": 1 }""")]
    [InlineData("[]")]
    [InlineData("""[{ "name": "source.zip", "browser_download_url": "https://github.com/source.zip" }]""")]
    [InlineData("""[{ "name": "setup.exe", "browser_download_url": null }]""")]
    public async Task CheckForUpdateAsync_ShouldLeaveTheDownloadUrlEmpty_WhenNoUsableAssetExists(string assets)
    {
        RespondWith(ReleaseJson(assets: assets));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldLeaveTheDownloadUrlEmpty_WhenTheReleaseHasNoAssets()
    {
        RespondWith(ReleaseJson(assets: null));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldUseAnEmptyChangelog_WhenTheBodyIsNull()
    {
        RespondWith(ReleaseJson(body: null));

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.Changelog.ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z", }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z" /* comment */ }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x" }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z""")]
    public async Task CheckForUpdateAsync_ShouldReportAFailedCheck_WhenTheReleaseJsonIsNotStrictlyValid(string json)
    {
        RespondWith(json);

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeTrue();
        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportAFailedCheck_WhenTheJsonIsNestedDeeperThanAllowed()
    {
        string deeplyNested = new string('[', 40) + new string(']', 40);
        RespondWith($$"""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z", "extra": {{deeplyNested}} }""");

        UpdateInfo result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.CheckFailed.ShouldBeTrue();
        result.IsUpdateAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldThrowArgumentNullException_WhenUpdateInfoIsNull()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => CreateSut().DownloadAndInstallAsync(null!, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DownloadAndInstallAsync_ShouldRejectTheDownload_WhenTheDownloadUrlIsMissing(string downloadUrl)
    {
        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.DownloadRejected);
        _logger.Collector.GetSnapshot().ShouldHaveSingleItem().Id.Id.ShouldBe(LogEventIds.Update.UpdateDownloadUrlMissing);
        await _download.DidNotReceiveWithAnyArgs().DownloadFileAsync(default!, default!, default!, default);
        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
    }

    [Theory]
    [MemberData(nameof(RejectedDownloadUrls))]
    public async Task DownloadAndInstallAsync_ShouldRejectTheDownload_WhenTheUrlIsNotAnApprovedHttpsGitHubUrl(string downloadUrl)
    {
        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.DownloadRejected);
        await _download.DidNotReceiveWithAnyArgs().DownloadFileAsync(default!, default!, default!, default);
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    [Theory]
    [MemberData(nameof(ApprovedDownloadUrls))]
    public async Task DownloadAndInstallAsync_ShouldDownloadFromEveryApprovedGitHubHost(string downloadUrl)
    {
        await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        await _download.Received(1).DownloadFileAsync(downloadUrl, Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>(), Arg.Any<Func<Uri, bool>?>());
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldStageTheDownloadInAFreshFolderBelowTemp()
    {
        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        string destination = DownloadedFile();
        string stagingDirectory = Path.GetDirectoryName(destination)!;
        Path.GetDirectoryName(stagingDirectory).ShouldBe(FakeTempDirectory);
        Path.GetFileName(stagingDirectory).ShouldMatch("^eBRestarter_Update_[0-9a-f]{32}$");
        Path.GetFileName(destination).ShouldBe("eBRestarter_Update_99.0.0.exe");
        _fileSystem.Received(1).CreateDirectory(stagingDirectory);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldStartTheVerifiedInstallerAndExit_WhenSetupSucceeds()
    {
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(0);

        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.Installed);
        string downloadedFile = DownloadedFile();
        _signatureVerifier.Received(1).IsTrustedPublisher(downloadedFile);
        await _processControl.Received(1).StartExecutableAsync(downloadedFile);
        _applicationLifetime.Received(1).ExitApplication(0);
        _fileSystem.DidNotReceiveWithAnyArgs().DeleteFile(default!);
    }

    // Inno Setup ends with 2 when the installation is cancelled before it starts and with 5 when it is cancelled
    // while it runs; null means that Setup did not start at all.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(-1)]
    [InlineData(null)]
    public async Task DownloadAndInstallAsync_ShouldKeepTheAppOpenAndWarn_WhenSetupDoesNotComplete(int? exitCode)
    {
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(exitCode);

        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.InstallerNotCompleted);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
        FakeLogRecord warning = _logger.Collector.GetSnapshot().Where(entry => entry.Level == LogLevel.Warning).ShouldHaveSingleItem();
        warning.Id.Id.ShouldBe(LogEventIds.Update.UpdateInstallerNotCompleted);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldDeleteTheFileAndNotStartIt_WhenTheSignatureIsNotTrusted()
    {
        _signatureVerifier.IsTrustedPublisher(Arg.Any<string>()).Returns(false);

        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.DownloadRejected);
        _fileSystem.Received(1).DeleteDirectory(Path.GetDirectoryName(DownloadedFile())!);
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(null)]
    public async Task DownloadAndInstallAsync_ShouldDeleteTheDownloadedSetup_AfterItRan(int? exitCode)
    {
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(exitCode);

        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        _fileSystem.Received().DeleteDirectory(Path.GetDirectoryName(DownloadedFile())!);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldDeleteTheFolderBeforeTheAppEnds_WhenSetupSucceeds()
    {
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(0);

        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _fileSystem.DeleteDirectory(Arg.Any<string>());
            _applicationLifetime.ExitApplication(0);
        });
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldKeepTheFileOpenFromTheCheckUntilSetupEnded()
    {
        Stream lockStream = Substitute.For<Stream>();
        _fileSystem.OpenRead(Arg.Any<string>()).Returns(lockStream);
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(1);

        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _fileSystem.OpenRead(DownloadedFile());
            _signatureVerifier.IsTrustedPublisher(DownloadedFile());
            _processControl.StartExecutableAsync(DownloadedFile());
            lockStream.Close();
            _fileSystem.DeleteDirectory(Arg.Any<string>());
        });
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task DownloadAndInstallAsync_ShouldStillReportTheOutcome_WhenTheFolderCannotBeDeleted(Type exceptionType)
    {
        _processControl.StartExecutableAsync(Arg.Any<string>()).Returns(1);
        _fileSystem.When(fileSystem => fileSystem.DeleteDirectory(Arg.Any<string>())).Throw((Exception)Activator.CreateInstance(exceptionType, "locked")!);

        UpdateInstallOutcome outcome = await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        outcome.ShouldBe(UpdateInstallOutcome.InstallerNotCompleted);
        _logger.Collector.GetSnapshot().ShouldContain(entry => entry.Id.Id == LogEventIds.Update.UpdateStagingCleanupFailed);
    }

    [Theory]
    [InlineData("https://objects.githubusercontent.com/file", true)]
    [InlineData("https://release-assets.githubusercontent.com/file", true)]
    [InlineData("https://GitHub.com/file", true)]
    [InlineData("https://evil.example/file", false)]
    [InlineData("http://github.com/file", false)]
    [InlineData("https://githubusercontent.com.evil.example/file", false)]
    public async Task DownloadAndInstallAsync_ShouldOnlyAcceptGitHubAsTheSourceAfterRedirects(string source, bool expected)
    {
        Func<Uri, bool>? isAllowedSource = null;
        _ = _download.DownloadFileAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IProgress<DownloadProgressStatus>>(),
            Arg.Any<CancellationToken>(),
            Arg.Do<Func<Uri, bool>?>(check => isAllowedSource = check));

        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        isAllowedSource.ShouldNotBeNull().Invoke(new Uri(source)).ShouldBe(expected);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldWrapTheFailure_WhenTheDownloadFails()
    {
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>(), Arg.Any<Func<Uri, bool>?>())
            .ThrowsAsync(new IOException("disk full"));

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken));

        exception.InnerException.ShouldBeOfType<IOException>();
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    private static UpdateInfo Update(string downloadUrl)
    {
        return new()
        {
            IsUpdateAvailable = true,
            LatestVersion = "99.0.0",
            DownloadUrl = downloadUrl,
        };
    }

    private static string ReleaseJson(
        string? tagName = "v99.0.0",
        string? assets = DefaultAssets,
        string? body = "Bug fixes")
    {
        string assetsProperty = assets is null ? string.Empty : $"\"assets\": {assets}, ";

        return $$"""{ "tag_name": {{JsonSerializer.Serialize(tagName)}}, {{assetsProperty}}"body": {{JsonSerializer.Serialize(body)}}, "published_at": "2026-11-30T12:00:00Z" }""";
    }

    private static string ReleaseJsonOfLength(int length)
    {
        int paddingLength = length - ReleaseJson(body: string.Empty).Length;

        return ReleaseJson(body: new string('a', paddingLength));
    }

    private AdapterGitHubUpdateService CreateSut()
    {
        return new(
            _applicationLifetime,
            _fileSystem,
            _download,
            _logger,
            _processControl,
            _restClient,
            _signatureVerifier);
    }

    private string DownloadedFile()
    {
        NSubstitute.Core.ICall call = _download.ReceivedCalls().Single(received => received.GetMethodInfo().Name == nameof(IOutboundPortHttpDownload.DownloadFileAsync));

        return (string)call.GetArguments()[1]!;
    }

    private void RespondWith(string content)
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = true, HttpStatusCode = HttpStatusCode.OK, Content = content });
    }
}
