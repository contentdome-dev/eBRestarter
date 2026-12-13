using System.ComponentModel;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Application.Cleanup.Ports.Outbound;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Dialogs;

[Trait("Category", "Mutation")]
public sealed class ViewModelDeleteBrowserContentMutationTests
{
    private static readonly List<string> CacheDirectories = ["C:\\Profile\\Cache", "C:\\Profile\\Code Cache"];
    private static readonly List<string> CookieDirectories = ["C:\\Profile\\Network"];

    private readonly IOutboundPortBrowser _browser = Substitute.For<IOutboundPortBrowser>();
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly IOutboundPortFileDeletion _fileDeletion = Substitute.For<IOutboundPortFileDeletion>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IOutboundPortApplicationValidator<DeleteBrowserContentRequest> _validator = Substitute.For<IOutboundPortApplicationValidator<DeleteBrowserContentRequest>>();

    public ViewModelDeleteBrowserContentMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _localization.RetrieveString("Cleanup_ConfigError").Returns("Cleanup_ConfigError {0}");
        _browserCatalog.Describe(BrowserType.Chrome).Returns(new BrowserInfo { Name = "Google Chrome", IconPath = "chrome.png" });
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_browser);
        _browser.ResolvePaths().Returns(new BrowserPaths(CacheDirectories, CookieDirectories, []));
        _validator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(ValidationResult.Success());

        // The deletion reports one finished directory, as the real service does while it works.
        _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<IProgress<int>>().Report(1);
                return Task.FromResult(0);
            });
    }

    private ViewModelDeleteBrowserContent Create(string selectedBrowser = "Chrome")
    {
        (Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository _) = InMemoryAppConfigRepository.CreateStore(new AppConfig { Browser = new BrowserSettings { Selected = selectedBrowser } });

        return new ViewModelDeleteBrowserContent(
            _browserCatalog,
            new DeleteBrowserContentUseCase(
                _browserFactory,
                _fileDeletion,
                _validator,
                NullLogger<DeleteBrowserContentUseCase>.Instance),
            _localization,
            NullLogger<ViewModelDeleteBrowserContent>.Instance,
            store);
    }

    private static List<object?> Record(INotifyPropertyChanged sut, string propertyName)
    {
        List<object?> values = new();
        sut.PropertyChanged += (sender, eventArgs) =>
        {
            if (eventArgs.PropertyName == propertyName)
            {
                values.Add(sender!.GetType().GetProperty(propertyName)!.GetValue(sender));
            }
        };

        return values;
    }

    private static async Task RunWithInlineProgressAsync(Func<Task> start)
    {
        Task running;

        using (InlineSynchronizationContext.Install())
        {
            running = start();
        }

        await running.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Constructor_ShouldDescribeTheConfiguredBrowser_IgnoringTheCase()
    {
        ViewModelDeleteBrowserContent sut = Create("chrome");

        sut.BrowserName.ShouldBe("Google Chrome");
        sut.BrowserIconPath.ShouldBe("chrome.png");
        sut.StatusText.ShouldBe("Cleanup_Ready");
        sut.ProgressText.ShouldBe("0 %");
        sut.ProgressMaximum.ShouldBe(100);
        sut.IsDeleteCookiesChecked.ShouldBeTrue();
        sut.IsDeleteInternetCacheChecked.ShouldBeTrue();
        sut.StartCleaningCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ShouldReportAConfigurationError_WhenTheBrowserIsUnknown()
    {
        ViewModelDeleteBrowserContent sut = Create("Netscape");

        sut.StatusText.ShouldBe("Cleanup_ConfigError Netscape");
        sut.BrowserName.ShouldBe("Cleanup_Loading");
        sut.BrowserIconPath.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void StartCleaning_ShouldRequireAtLeastOneKindOfContent(bool deleteCookies, bool deleteCache, bool expectedCanStart)
    {
        ViewModelDeleteBrowserContent sut = Create();

        sut.IsDeleteCookiesChecked = deleteCookies;
        sut.IsDeleteInternetCacheChecked = deleteCache;

        sut.StartCleaningCommand.CanExecute(null).ShouldBe(expectedCanStart);
    }

    [Fact]
    public async Task StartCleaning_ShouldShowEveryStageAndThePercentage()
    {
        ViewModelDeleteBrowserContent sut = Create();
        List<object?> statusTexts = Record(sut, nameof(ViewModelDeleteBrowserContent.StatusText));
        List<object?> progressTexts = Record(sut, nameof(ViewModelDeleteBrowserContent.ProgressText));

        await RunWithInlineProgressAsync(() => sut.StartCleaningCommand.ExecuteAsync(null));

        statusTexts.ShouldBe(new object?[] { "Cleanup_Analyzing", "Cleanup_Running", "Cleanup_Finished" });
        progressTexts.ShouldBe(new object?[] { "33 %", "100 %" });
        sut.ProgressValue.ShouldBe(3);
        sut.ProgressMaximum.ShouldBe(3);
        sut.IsBusy.ShouldBeFalse();
        await _browser.DidNotReceiveWithAnyArgs().CloseAsync(default);
    }

    [Fact]
    public async Task StartCleaning_ShouldSayHowManyFilesStayed()
    {
        _localization.RetrieveString("Cleanup_FinishedWithLeftovers").Returns("{0} stayed");
        _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<IProgress<int>>().Report(1);
                return Task.FromResult(4);
            });
        ViewModelDeleteBrowserContent sut = Create();

        await RunWithInlineProgressAsync(() => sut.StartCleaningCommand.ExecuteAsync(null));

        sut.StatusText.ShouldBe("4 stayed");
    }

    [Fact]
    public async Task StartCleaning_ShouldOnlyDeleteTheCheckedContent()
    {
        ViewModelDeleteBrowserContent sut = Create();
        sut.IsDeleteInternetCacheChecked = false;

        await RunWithInlineProgressAsync(() => sut.StartCleaningCommand.ExecuteAsync(null));

        await _fileDeletion.Received(1).DeleteFilesAsync(
            Arg.Is<IReadOnlyList<string>>(directories => directories.SequenceEqual(CookieDirectories)),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ForceCloseAndContinue_ShouldCloseTheBrowserFirst()
    {
        ViewModelDeleteBrowserContent sut = Create();
        List<object?> statusTexts = Record(sut, nameof(ViewModelDeleteBrowserContent.StatusText));
        List<object?> maximumValues = Record(sut, nameof(ViewModelDeleteBrowserContent.ProgressMaximum));

        await RunWithInlineProgressAsync(() => sut.ForceCloseAndContinueCommand.ExecuteAsync(null));

        await _browser.Received(1).CloseAsync(Arg.Any<CancellationToken>());
        statusTexts[0].ShouldBe("Cleanup_ClosingBrowser");
        statusTexts[^1].ShouldBe("Cleanup_Finished");
        maximumValues.ShouldBe(new object?[] { 1d, 3d });
        sut.ProgressText.ShouldBe("100 %");
    }

    [Fact]
    public async Task StartCleaning_ShouldReportAConflict_WhileTheBrowserRuns()
    {
        _browser.IsRunning.Returns(true);
        ViewModelDeleteBrowserContent sut = Create();

        await sut.StartCleaningCommand.ExecuteAsync(null);

        sut.IsProcessConflict.ShouldBeTrue();
        sut.StatusText.ShouldBe("Cleanup_BrowserRunning");
        sut.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task CancelConflict_ShouldCloseTheConflictAndReportTheCancellation()
    {
        _browser.IsRunning.Returns(true);
        ViewModelDeleteBrowserContent sut = Create();
        await sut.StartCleaningCommand.ExecuteAsync(null);

        sut.CancelConflictCommand.Execute(null);

        sut.IsProcessConflict.ShouldBeFalse();
        sut.StatusText.ShouldBe("Cleanup_CanceledByUser");
    }

    [Fact]
    public async Task ForceCloseAndContinue_ShouldCloseTheConflict()
    {
        _browser.IsRunning.Returns(true, false);
        ViewModelDeleteBrowserContent sut = Create();
        await sut.StartCleaningCommand.ExecuteAsync(null);

        await RunWithInlineProgressAsync(() => sut.ForceCloseAndContinueCommand.ExecuteAsync(null));

        sut.IsProcessConflict.ShouldBeFalse();
        sut.StatusText.ShouldBe("Cleanup_Finished");
    }

    [Fact]
    public async Task StartCleaning_ShouldReportThatThereIsNothingToClean()
    {
        _browser.ResolvePaths().Returns(new BrowserPaths([], [], []));
        ViewModelDeleteBrowserContent sut = Create();

        await sut.StartCleaningCommand.ExecuteAsync(null);

        sut.StatusText.ShouldBe("Cleanup_NoPaths");
    }

    [Fact]
    public async Task StartCleaning_ShouldReportAFailure_WhenTheRequestIsRejected()
    {
        _validator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(ValidationResult.Fail("invalid"));
        ViewModelDeleteBrowserContent sut = Create();

        await sut.StartCleaningCommand.ExecuteAsync(null);

        sut.StatusText.ShouldBe("Cleanup_Failed");
    }

    [Fact]
    public async Task StartCleaning_ShouldReportAFailure_WhenTheCleanupThrows()
    {
        _validator.Validate(Arg.Any<DeleteBrowserContentRequest>()).Returns(_ => throw new InvalidOperationException("validator broken"));
        ViewModelDeleteBrowserContent sut = Create();

        await sut.StartCleaningCommand.ExecuteAsync(null);

        sut.StatusText.ShouldBe("Cleanup_Failed");
        sut.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task CancelCleaning_ShouldStopTheRunningCleanupAndReportTheCancellation()
    {
        TaskCompletionSource<int> deletion = new();
        CancellationToken deletionToken = default;
        _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                deletionToken = call.Arg<CancellationToken>();
                return deletion.Task;
            });
        ViewModelDeleteBrowserContent sut = Create();
        Task running = sut.StartCleaningCommand.ExecuteAsync(null);

        sut.IsBusy.ShouldBeTrue();
        sut.StartCleaningCommand.CanExecute(null).ShouldBeFalse();
        sut.CancelCleaningCommand.CanExecute(null).ShouldBeTrue();

        sut.CancelCleaningCommand.Execute(null);

        sut.StatusText.ShouldBe("Cleanup_Canceling");
        deletionToken.IsCancellationRequested.ShouldBeTrue();

        deletion.SetCanceled(deletionToken);
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        sut.StatusText.ShouldBe("Cleanup_CanceledByUser");
        sut.IsBusy.ShouldBeFalse();
        sut.CancelCleaningCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public void StartCleaning_ShouldBeBlocked_WhenTheSettingsNameAnUnknownBrowser()
    {
        ViewModelDeleteBrowserContent sut = Create("Netscape");

        sut.StartCleaningCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task StartCleaning_ShouldCleanEdge_AsLongAsNoBrowserIsChosen()
    {
        _browserCatalog.Describe(BrowserType.Edge).Returns(new BrowserInfo { Name = "Microsoft Edge", IconPath = "edge.png" });
        ViewModelDeleteBrowserContent sut = Create(string.Empty);

        sut.BrowserName.ShouldBe("Microsoft Edge");
        sut.StartCleaningCommand.CanExecute(null).ShouldBeTrue();
        await RunWithInlineProgressAsync(() => sut.StartCleaningCommand.ExecuteAsync(null));

        _browserFactory.Received().Create(BrowserType.Edge);
    }

    [Fact]
    public void TryAllowClosing_ShouldLetTheDialogClose_WhenNoCleanupRuns()
    {
        Create().TryAllowClosing().ShouldBeTrue();
    }

    [Fact]
    public async Task TryAllowClosing_ShouldKeepTheDialogOpenAndCancelTheRunningCleanup()
    {
        TaskCompletionSource<int> deletion = new();
        CancellationToken deletionToken = default;
        _fileDeletion.DeleteFilesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                deletionToken = call.Arg<CancellationToken>();
                return deletion.Task;
            });
        ViewModelDeleteBrowserContent sut = Create();
        Task running = sut.StartCleaningCommand.ExecuteAsync(null);

        sut.TryAllowClosing().ShouldBeFalse();

        deletionToken.IsCancellationRequested.ShouldBeTrue();
        deletion.SetCanceled(deletionToken);
        await running;
        sut.TryAllowClosing().ShouldBeTrue();
    }
}
