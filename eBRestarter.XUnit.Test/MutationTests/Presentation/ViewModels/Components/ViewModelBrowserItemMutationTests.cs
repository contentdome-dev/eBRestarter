using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

[Trait("Category", "Mutation")]
public sealed class ViewModelBrowserItemMutationTests
{
    private const string DownloadUrl = "https://download.example/chrome-installer.exe";
    private const string InstallerPath = "D:\\Downloads\\Google Chrome_Installer.exe";

    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly IOutboundPortHttpDownload _download = Substitute.For<IOutboundPortHttpDownload>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IOutboundPortOsAppPathProvider _paths = Substitute.For<IOutboundPortOsAppPathProvider>();
    private readonly IOutboundPortOsProcessControl _processControl = Substitute.For<IOutboundPortOsProcessControl>();
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier = Substitute.For<IOutboundPortExecutableSignatureVerifier>();

    public ViewModelBrowserItemMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _localization.RetrieveString("Browser_VersionPrefix").Returns("Version:");
        _paths.RetrieveDownloadsPath().Returns("D:\\Downloads");
        _fileSystem.CombinePaths(Arg.Any<string[]>()).Returns(call => string.Join("\\", call.Arg<string[]>()));
        _fileSystem.FileExists(InstallerPath).Returns(true);
        _signatureVerifier.IsTrustedPublisher(InstallerPath).Returns(true);
    }

    private static BrowserInfo Chrome(bool isInstalled, string version = "", string downloadUrl = DownloadUrl)
    {
        return new()
        {
            Type = BrowserType.Chrome,
            Name = "Google Chrome",
            Version = version,
            IsInstalled = isInstalled,
            IconPath = "chrome.png",
            DownloadUrl = downloadUrl,
        };
    }

    private ViewModelBrowserItem Create(BrowserInfo browserInfo, ILogger<ViewModelBrowserItem>? logger = null)
    {
        return new(
            browserInfo,
            new DownloadBrowserUseCase(
                _download,
                _fileSystem,
                NullLogger<DownloadBrowserUseCase>.Instance,
                _paths,
                _processControl,
                _signatureVerifier),
            _browserCatalog,
            _dialogService,
            _localization,
            logger ?? NullLogger<ViewModelBrowserItem>.Instance);
    }

    private TaskCompletionSource PendingDownload()
    {
        TaskCompletionSource download = new();
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .Returns(download.Task);
        return download;
    }

    [Fact]
    public void Constructor_ShouldDescribeAnInstalledBrowser()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: true, version: "131.0"));

        sut.BrowserType.ShouldBe(BrowserType.Chrome);
        sut.HeaderTitleBrowser.ShouldBe("Google Chrome");
        sut.HeaderImageBrowser.ShouldBe("chrome.png");
        sut.BrowserVersionText.ShouldBe("Version: 131.0");
        sut.DownloadSizeText.ShouldBeEmpty();
        sut.IsNotInstalled.ShouldBeFalse();
        sut.IsDownloadOfferVisible.ShouldBeFalse();
        sut.IsDownloadProgressVisible.ShouldBeFalse();
        sut.IsChooseButtonVisible.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ShouldOfferTheDownloadOfAMissingBrowser()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        sut.BrowserVersionText.ShouldBe("Browser_NotInstalled");
        sut.IsNotInstalled.ShouldBeTrue();
        sut.IsDownloadOfferVisible.ShouldBeTrue();
        sut.IsDownloadProgressVisible.ShouldBeFalse();
        sut.IsDownloading.ShouldBeFalse();
        sut.IsChooseButtonVisible.ShouldBeFalse();
    }

    [Fact]
    public void ChooseBrowser_ShouldSelectThisBrowser()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: true));

        sut.ChooseBrowserCommand.Execute(null);

        _browserCatalog.Received(1).SelectBrowser(BrowserType.Chrome);
    }

    [Fact]
    public async Task ToggleDownload_ShouldShowTheProgress_WhileTheInstallerDownloads()
    {
        TaskCompletionSource download = PendingDownload();
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        Task running = sut.ToggleDownloadCommand.ExecuteAsync(null);

        sut.IsDownloadActive.ShouldBeTrue();
        sut.IsDownloading.ShouldBeTrue();
        sut.IsDownloadProgressVisible.ShouldBeTrue();
        sut.IsDownloadOfferVisible.ShouldBeFalse();
        sut.BrowserVersionText.ShouldBeEmpty();
        await _download.Received(1).DownloadFileAsync(DownloadUrl, InstallerPath, Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>());

        download.SetResult();
        await running.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ToggleDownload_ShouldShowTheDownloadedMegabytes()
    {
        using CultureScope culture = CultureScope.Invariant();
        TaskCompletionSource download = new();
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<IProgress<DownloadProgressStatus>>().Report(new DownloadProgressStatus(1_572_864, 3_145_728, 50));
                return download.Task;
            });
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));
        Task running;

        using (InlineSynchronizationContext.Install())
        {
            running = sut.ToggleDownloadCommand.ExecuteAsync(null);
        }

        sut.DownloadProgressValue.ShouldBe(50);
        sut.DownloadSizeText.ShouldBe("1.50 MB / 3.00 MB");

        download.SetResult();
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        sut.DownloadProgressValue.ShouldBe(0);
        sut.DownloadSizeText.ShouldBeEmpty();
    }

    [Fact]
    public async Task ToggleDownload_ShouldResetTheEntry_WhenTheDownloadEnds()
    {
        _dialogService.ShowYesNoDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>()).Returns(false);
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        sut.IsDownloadActive.ShouldBeFalse();
        sut.IsDownloadOfferVisible.ShouldBeTrue();
        sut.BrowserVersionText.ShouldBe("Browser_NotInstalled");
    }

    [Fact]
    public async Task ToggleDownload_ShouldStartTheTrustedInstaller_WhenTheUserAgrees()
    {
        _dialogService.ShowYesNoDialogAsync("Install_DialogTitle", "Install_DialogQuestion", Arg.Any<DialogIcon>()).Returns(true);
        _processControl.StartExecutableAsync(InstallerPath).Returns(0);
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        await _processControl.Received(1).StartExecutableAsync(InstallerPath);
        await _dialogService.Received(1).ShowMessageAsync("Install_FinishedTitle", "Install_FinishedMessage", DialogIcon.Success);
    }

    [Theory]
    [InlineData(1602)]
    [InlineData(null)]
    public async Task ToggleDownload_ShouldSayThatTheBrowserWasNotInstalled_WhenTheInstallerDoesNotComplete(int? exitCode)
    {
        _dialogService.ShowYesNoDialogAsync("Install_DialogTitle", "Install_DialogQuestion", Arg.Any<DialogIcon>()).Returns(true);
        _processControl.StartExecutableAsync(InstallerPath).Returns(exitCode);
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Install_FailedTitle", "Install_FailedMessage", DialogIcon.Error);
        await _dialogService.DidNotReceive().ShowMessageAsync("Install_FinishedTitle", Arg.Any<string>(), Arg.Any<DialogIcon>());
    }

    [Fact]
    public async Task ToggleDownload_ShouldSayThatTheBrowserWasNotInstalled_WhenTheInstallerCannotRun()
    {
        _dialogService.ShowYesNoDialogAsync("Install_DialogTitle", "Install_DialogQuestion", Arg.Any<DialogIcon>()).Returns(true);
        _processControl.StartExecutableAsync(InstallerPath).Returns(Task.FromException<int?>(new InvalidOperationException("The operation was canceled by the user.")));
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Install_FailedTitle", "Install_FailedMessage", DialogIcon.Error);
    }

    [Fact]
    public async Task ToggleDownload_ShouldNotStartTheInstaller_WhenTheUserDeclines()
    {
        _dialogService.ShowYesNoDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>()).Returns(false);
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowYesNoDialogAsync("Install_DialogTitle", "Install_DialogQuestion", Arg.Any<DialogIcon>());
        await _processControl.DidNotReceiveWithAnyArgs().StartExecutableAsync(default!);
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public async Task ToggleDownload_ShouldNotAskToInstall_WhenTheDownloadPathIsMissing()
    {
        _fileSystem.CombinePaths(Arg.Any<string[]>()).Returns(string.Empty);
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        await _dialogService.DidNotReceiveWithAnyArgs().ShowYesNoDialogAsync(default!, default!, default);
        sut.IsDownloadActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ToggleDownload_ShouldRemoveThePartialFile_WhenTheDownloadFails()
    {
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("connection lost"));
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        _fileSystem.Received(1).DeleteFile(InstallerPath);
        sut.IsDownloadActive.ShouldBeFalse();
        await _dialogService.DidNotReceiveWithAnyArgs().ShowYesNoDialogAsync(default!, default!, default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ToggleDownload_ShouldNotStart_WithoutADownloadUrl(string downloadUrl)
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false, downloadUrl: downloadUrl));
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        changedProperties.ShouldNotContain(nameof(ViewModelBrowserItem.IsDownloadActive));
        await _download.DidNotReceiveWithAnyArgs().DownloadFileAsync(default!, default!, default!, default);
        _fileSystem.DidNotReceiveWithAnyArgs().FileExists(default!);
    }

    [Fact]
    public async Task ToggleDownload_ShouldCancelTheRunningDownloadAndRemoveThePartialFile()
    {
        CancellationToken downloadToken = default;
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                downloadToken = call.Arg<CancellationToken>();
                return Task.Delay(Timeout.Infinite, downloadToken);
            });
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));
        Task running = sut.ToggleDownloadCommand.ExecuteAsync(null);

        await sut.ToggleDownloadCommand.ExecuteAsync(null);
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        downloadToken.IsCancellationRequested.ShouldBeTrue();
        _fileSystem.Received(1).DeleteFile(InstallerPath);
        sut.IsDownloadActive.ShouldBeFalse();
        sut.BrowserVersionText.ShouldBe("Browser_NotInstalled");
    }

    [Fact]
    public async Task ToggleDownload_ShouldNotLogACancelByTheUserAsAnError()
    {
        FakeLogger<ViewModelBrowserItem> logger = new();
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>()));
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false), logger);
        Task running = sut.ToggleDownloadCommand.ExecuteAsync(null);

        await sut.ToggleDownloadCommand.ExecuteAsync(null);
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Level >= LogLevel.Error);
        _fileSystem.Received(1).DeleteFile(InstallerPath);
    }

    [Fact]
    public async Task ToggleDownload_ShouldKeepANewDownloadRunning_WhenTheCancelledDownloadEndsLater()
    {
        TaskCompletionSource cancelledDownload = new();
        CancellationToken newDownloadToken = default;
        _download.DownloadFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IProgress<DownloadProgressStatus>>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => cancelledDownload.Task,
                call =>
                {
                    newDownloadToken = call.Arg<CancellationToken>();
                    return Task.Delay(Timeout.Infinite, newDownloadToken);
                });
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));
        Task firstDownload = sut.ToggleDownloadCommand.ExecuteAsync(null);
        await sut.ToggleDownloadCommand.ExecuteAsync(null);
        Task secondDownload = sut.ToggleDownloadCommand.ExecuteAsync(null);

        cancelledDownload.SetCanceled();
        await firstDownload.WaitAsync(TimeSpan.FromSeconds(5));

        sut.IsDownloadActive.ShouldBeTrue();
        await sut.ToggleDownloadCommand.ExecuteAsync(null);
        await secondDownload.WaitAsync(TimeSpan.FromSeconds(5));
        newDownloadToken.IsCancellationRequested.ShouldBeTrue();
        sut.IsDownloadActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ToggleDownload_ShouldResetTheEntryImmediately_WhenTheUserCancels()
    {
        TaskCompletionSource download = PendingDownload();
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));
        Task running = sut.ToggleDownloadCommand.ExecuteAsync(null);

        await sut.ToggleDownloadCommand.ExecuteAsync(null);

        sut.IsDownloadActive.ShouldBeFalse();
        sut.IsDownloadOfferVisible.ShouldBeTrue();
        sut.BrowserVersionText.ShouldBe("Browser_NotInstalled");

        download.SetResult();
        await running.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Update_ShouldRefreshTheEntry_WhenTheBrowserWasInstalled()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: false));
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        sut.Update(Chrome(isInstalled: true, version: ""));

        sut.BrowserVersionText.ShouldBe("Version: ");
        sut.IsNotInstalled.ShouldBeFalse();
        changedProperties.ShouldContain(nameof(ViewModelBrowserItem.IsChooseButtonVisible));
        changedProperties.ShouldContain(nameof(ViewModelBrowserItem.IsDownloadOfferVisible));
        changedProperties.ShouldContain(nameof(ViewModelBrowserItem.IsDownloadProgressVisible));
        changedProperties.ShouldContain(nameof(ViewModelBrowserItem.IsInUse));
        changedProperties.ShouldContain(nameof(ViewModelBrowserItem.IsNotInstalled));
    }

    [Fact]
    public void Update_ShouldShowTheNewVersion_WhenOnlyTheVersionChanged()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: true, version: "131.0"));

        sut.Update(Chrome(isInstalled: true, version: "132.0"));

        sut.BrowserVersionText.ShouldBe("Version: 132.0");
    }

    [Fact]
    public void Update_ShouldChangeNothing_WhenInstallStateAndVersionAreUnchanged()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: true, version: "131.0"));
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        sut.Update(Chrome(isInstalled: true, version: "131.0"));

        changedProperties.ShouldBeEmpty();
    }

    [Fact]
    public void Update_ShouldRejectAMissingBrowserInfo()
    {
        ViewModelBrowserItem sut = Create(Chrome(isInstalled: true));

        Should.Throw<ArgumentNullException>(() => sut.Update(null!));
    }
}
