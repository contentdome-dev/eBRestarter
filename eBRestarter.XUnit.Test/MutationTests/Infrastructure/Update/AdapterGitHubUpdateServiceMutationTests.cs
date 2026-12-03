using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Update.Adapters.Outbound;
using ApiHttpMethod = eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums.HttpMethod;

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
            Arg.Is<ApiRequest>(request => request.Url == LatestReleaseApiUrl && request.Method == ApiHttpMethod.GET),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportTheNewerRelease_WhenTheResponseIsValid()
    {
        RespondWith(ReleaseJson());

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBe("99.0.0");
        result.DownloadUrl.ShouldBe(SetupUrl);
        result.Changelog.ShouldBe("Bug fixes");
        result.PublishedAt.ShouldBe(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheRequestFailsEvenIfContentIsPresent()
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = false, StatusCode = ResponseCode.NoConnectionToServer, Content = ReleaseJson() });

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheSuccessfulResponseHasNoContent(string? content)
    {
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldAcceptAPayload_WhenItHasExactlyTheMaximumLength()
    {
        RespondWith(ReleaseJsonOfLength(MaximumPayloadLength));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.LatestVersion.ShouldBe("99.0.0");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldRejectThePayload_WhenItExceedsTheMaximumLength()
    {
        RespondWith(ReleaseJsonOfLength(MaximumPayloadLength + 1));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldFallBackToVersionZero_WhenTheTagNameIsNull()
    {
        RespondWith(ReleaseJson(tagName: null));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe("0.0.0");
        result.CurrentVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheTagIsNotAVersion()
    {
        RespondWith(ReleaseJson(tagName: "vNext"));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.CurrentVersion.ShouldBe(CurrentVersion);
        result.LatestVersion.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheLatestReleaseEqualsTheCurrentVersion()
    {
        RespondWith(ReleaseJson(tagName: "v" + CurrentVersion));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe(CurrentVersion);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheLatestReleaseIsOlder()
    {
        RespondWith(ReleaseJson(tagName: "v0.0.1"));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
        result.LatestVersion.ShouldBe("0.0.1");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldTakeTheFirstExecutableOrInstallerAsset()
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

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe("https://github.com/eBRestarter.msi");
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldAcceptAnExecutableAsset_WhenNoInstallerExists()
    {
        RespondWith(ReleaseJson(assets: """[{ "name": "readme.md", "browser_download_url": "https://github.com/readme.md" }, { "name": "Setup.EXE", "browser_download_url": "https://github.com/Setup.EXE" }]"""));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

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

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldLeaveTheDownloadUrlEmpty_WhenTheReleaseHasNoAssets()
    {
        RespondWith(ReleaseJson(assets: null));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.DownloadUrl.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldUseAnEmptyChangelog_WhenTheBodyIsNull()
    {
        RespondWith(ReleaseJson(body: null));

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeTrue();
        result.Changelog.ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z", }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z" /* comment */ }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x" }""")]
    [InlineData("""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z""")]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheReleaseJsonIsNotStrictlyValid(string json)
    {
        RespondWith(json);

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

        result.IsUpdateAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckForUpdateAsync_ShouldReportNoUpdate_WhenTheJsonIsNestedDeeperThanAllowed()
    {
        string deeplyNested = new string('[', 40) + new string(']', 40);
        RespondWith($$"""{ "tag_name": "v99.0.0", "assets": [], "body": "x", "published_at": "2026-11-30T12:00:00Z", "extra": {{deeplyNested}} }""");

        var result = await CreateSut().CheckForUpdateAsync(TestContext.Current.CancellationToken);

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
    public async Task DownloadAndInstallAsync_ShouldDoNothing_WhenTheDownloadUrlIsMissing(string downloadUrl)
    {
        await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        await _download.DidNotReceiveWithAnyArgs().DownloadFileAsync(default!, default!, default!, default);
        _fileSystem.DidNotReceiveWithAnyArgs().CreateDirectory(default!);
    }

    [Theory]
    [MemberData(nameof(RejectedDownloadUrls))]
    public async Task DownloadAndInstallAsync_ShouldRefuseTheDownload_WhenTheUrlIsNotAnApprovedHttpsGitHubUrl(string downloadUrl)
    {
        await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        await _download.DidNotReceiveWithAnyArgs().DownloadFileAsync(default!, default!, default!, default);
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    [Theory]
    [MemberData(nameof(ApprovedDownloadUrls))]
    public async Task DownloadAndInstallAsync_ShouldDownloadFromEveryApprovedGitHubHost(string downloadUrl)
    {
        await CreateSut().DownloadAndInstallAsync(Update(downloadUrl), TestContext.Current.CancellationToken);

        await _download.Received(1).DownloadFileAsync(downloadUrl, Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>());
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
    public async Task DownloadAndInstallAsync_ShouldStartTheVerifiedInstallerAndExit_WhenTheSignatureIsTrusted()
    {
        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        string downloadedFile = DownloadedFile();
        _signatureVerifier.Received(1).IsTrustedPublisher(downloadedFile);
        await _processControl.Received(1).StartExecutableAsync(downloadedFile);
        _applicationLifetime.Received(1).ExitApplication(0);
        _fileSystem.DidNotReceiveWithAnyArgs().DeleteFile(default!);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldDeleteTheFileAndNotStartIt_WhenTheSignatureIsNotTrusted()
    {
        _signatureVerifier.IsTrustedPublisher(Arg.Any<string>()).Returns(false);

        await CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken);

        _fileSystem.Received(1).DeleteFile(DownloadedFile());
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_ShouldWrapTheFailure_WhenTheDownloadFails()
    {
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("disk full"));

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => CreateSut().DownloadAndInstallAsync(Update(SetupUrl), TestContext.Current.CancellationToken));

        exception.InnerException.ShouldBeOfType<IOException>();
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        _applicationLifetime.DidNotReceiveWithAnyArgs().ExitApplication(default);
    }

    private static UpdateInfo Update(string downloadUrl) => new()
    {
        IsUpdateAvailable = true,
        LatestVersion = "99.0.0",
        DownloadUrl = downloadUrl,
    };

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

    private AdapterGitHubUpdateService CreateSut() => new(
        _applicationLifetime,
        _fileSystem,
        _download,
        new FakeLogger<AdapterGitHubUpdateService>(),
        _processControl,
        _restClient,
        _signatureVerifier);

    private string DownloadedFile()
    {
        var call = _download.ReceivedCalls().Single(received => received.GetMethodInfo().Name == nameof(IOutboundPortHttpDownload.DownloadFileAsync));

        return (string)call.GetArguments()[1]!;
    }

    private void RespondWith(string content) =>
        _restClient.ExecuteGetAsync(Arg.Any<ApiRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ApiResponse { IsSuccess = true, StatusCode = ResponseCode.Success, Content = content });
}
