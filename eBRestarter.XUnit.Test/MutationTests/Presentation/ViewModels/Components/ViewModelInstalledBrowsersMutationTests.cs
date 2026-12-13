using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.UseCases;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

[Trait("Category", "Mutation")]
public sealed class ViewModelInstalledBrowsersMutationTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly ImmediateUiDispatcher _dispatcher = new();

    private IInboundPortSettingsStore _store = null!;

    public ViewModelInstalledBrowsersMutationTests()
    {
        SetBrowsers(edgeInstalled: false);
    }

    private ImmediateUiDispatcher.ManualTimer Timer => _dispatcher.Timers.ShouldHaveSingleItem();

    private void SetBrowsers(bool edgeInstalled)
    {
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(new List<BrowserInfo>
        {
            new() { Type = BrowserType.Chrome, Name = "Google Chrome", IsInstalled = true, Version = "131" },
            new() { Type = BrowserType.Firefox, Name = "Mozilla Firefox", IsInstalled = true, Version = "133" },
            new() { Type = BrowserType.Edge, Name = "Microsoft Edge", IsInstalled = edgeInstalled, Version = edgeInstalled ? "131" : string.Empty },
        }));
    }

    private ViewModelInstalledBrowsers Create(string selectedBrowser = "Chrome")
    {
        (_store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig { Browser = new BrowserSettings { Selected = selectedBrowser } });

        return new ViewModelInstalledBrowsers(
            _browserCatalog,
            Substitute.For<IDialogService>(),
            new DownloadBrowserUseCase(
                Substitute.For<IOutboundPortHttpDownload>(),
                Substitute.For<IOutboundPortFileSystem>(),
                NullLogger<DownloadBrowserUseCase>.Instance,
                Substitute.For<IOutboundPortOsAppPathProvider>(),
                Substitute.For<IOutboundPortOsProcessControl>(),
                Substitute.For<IOutboundPortExecutableSignatureVerifier>()),
            Substitute.For<ILocalizationProvider>(),
            NullLoggerFactory.Instance,
            _store,
            _dispatcher);
    }

    private static ViewModelBrowserItem Entry(ViewModelInstalledBrowsers sut, BrowserType type)
    {
        return sut.Browsers.Single(browser => browser.BrowserType == type);
    }

    [Fact]
    public void Constructor_ShouldReportTheBrowserInUse_AndStartTheRefreshTimer()
    {
        ViewModelInstalledBrowsers sut = Create();

        sut.HasBrowserInUse.ShouldBeTrue();
        Timer.IsRunning.ShouldBeTrue();
        Timer.Interval.ShouldBe(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Constructor_ShouldReportNoBrowserInUse_UntilTheListIsLoaded()
    {
        _browserCatalog.FindBrowsersAsync().Returns(new TaskCompletionSource<IReadOnlyList<BrowserInfo>>().Task);

        ViewModelInstalledBrowsers sut = Create();

        sut.BrowserInUseName.ShouldBeEmpty();
        sut.HasBrowserInUse.ShouldBeFalse();
        sut.Browsers.ShouldBeEmpty();
    }

    [Fact]
    public void Tick_ShouldUpdateTheExistingEntries()
    {
        ViewModelInstalledBrowsers sut = Create();
        ViewModelBrowserItem edge = Entry(sut, BrowserType.Edge);
        SetBrowsers(edgeInstalled: true);

        Timer.Fire();

        sut.Browsers.Count.ShouldBe(3);
        Entry(sut, BrowserType.Edge).ShouldBeSameAs(edge);
        edge.IsNotInstalled.ShouldBeFalse();
    }

    [Fact]
    public void ChoosingABrowserThatIsNotInstalled_ShouldClearTheBrowserInUse()
    {
        ViewModelInstalledBrowsers sut = Create();

        _store.Update(config => config with { Browser = config.Browser with { Selected = "Edge" } });

        sut.BrowserInUseName.ShouldBeEmpty();
        sut.HasBrowserInUse.ShouldBeFalse();
    }

    [Fact]
    public void Tick_ShouldRefreshOnEveryTick()
    {
        ViewModelInstalledBrowsers sut = Create();
        Timer.Fire();
        SetBrowsers(edgeInstalled: true);

        Timer.Fire();

        Entry(sut, BrowserType.Edge).IsNotInstalled.ShouldBeFalse();
        _browserCatalog.Received(3).FindBrowsersAsync();
    }

    [Fact]
    public void Tick_ShouldBeSkipped_WhileThePreviousRefreshRuns()
    {
        ViewModelInstalledBrowsers sut = Create();
        TaskCompletionSource<IReadOnlyList<BrowserInfo>> pendingRefresh = new();
        _browserCatalog.FindBrowsersAsync().Returns(pendingRefresh.Task);
        Timer.Fire();

        Timer.Fire();

        _browserCatalog.Received(2).FindBrowsersAsync();
        pendingRefresh.SetResult(new List<BrowserInfo>());

        Timer.Fire();

        _browserCatalog.Received(3).FindBrowsersAsync();
        sut.Browsers.Count.ShouldBe(3);
    }

    [Fact]
    public void Dispose_ShouldStopRefreshingAndFollowingTheSettings()
    {
        ViewModelInstalledBrowsers sut = Create();

        sut.Dispose();
        _store.Update(config => config with { Browser = config.Browser with { Selected = "Firefox" } });

        Timer.IsRunning.ShouldBeFalse();
        sut.BrowserInUseName.ShouldBe("Google Chrome");
    }
}
