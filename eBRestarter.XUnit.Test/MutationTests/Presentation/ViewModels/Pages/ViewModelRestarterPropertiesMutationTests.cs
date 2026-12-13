using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Cleanup.UseCases;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelRestarterPropertiesMutationTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ImmediateUiDispatcher _dispatcher = new();
    private readonly IUIOptionsProvider _options = Substitute.For<IUIOptionsProvider>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 9, 30, 0, TimeSpan.Zero));
    private readonly IUrlLauncher _urlLauncher = Substitute.For<IUrlLauncher>();

    private InMemoryAppConfigRepository _repository = null!;
    private IInboundPortSettingsStore _store = null!;

    public ViewModelRestarterPropertiesMutationTests()
    {
        SetInstalledBrowser(true);
        _options.GetBrowserCacheOptions().Returns(new List<BrowserCacheDeleteOption> { new("Off", 0), new("Daily", 1), new("Weekly", 7) });
    }

    private ImmediateUiDispatcher.ManualTimer Timer => _dispatcher.Timers.ShouldHaveSingleItem();

    private void SetInstalledBrowser(bool isInstalled)
    {
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(new List<BrowserInfo> { new() { IsInstalled = isInstalled } }));
    }

    private ViewModelRestarterProperties Create(AppConfig? config = null)
    {
        (_store, _repository) = InMemoryAppConfigRepository.CreateStore(config ?? new AppConfig());

        return new ViewModelRestarterProperties(
            _browserCatalog,
            _dialogService,
            NullLogger<ViewModelRestarterProperties>.Instance,
            new ScheduleBrowserCleanupUseCase(_store, _time),
            _store,
            _options,
            _dispatcher,
            _urlLauncher);
    }

    [Fact]
    public void Constructor_ShouldRequireCleanupOptions()
    {
        _options.GetBrowserCacheOptions().Returns(new List<BrowserCacheDeleteOption>());

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => Create());

        exception.Message.ShouldContain(nameof(IUIOptionsProvider.GetBrowserCacheOptions));
    }

    [Theory]
    [InlineData(7, 7)]
    [InlineData(1, 1)]
    [InlineData(5, 0)]
    public void Constructor_ShouldSelectTheStoredCleanupInterval_OrTheFirstOption(int storedDays, int expectedDays)
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Browser = new BrowserSettings { DeleteBrowserCacheIntervalDays = storedDays } });

        sut.SelectedDeleteBrowserCacheOption.Days.ShouldBe(expectedDays);
    }

    [Fact]
    public void Constructor_ShouldShowAClampedRuntime_WithoutWritingTheSettings()
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Browser = new BrowserSettings { RuntimeHours = 20, RuntimePauseSeconds = 99 } });

        sut.RuntimeHours.ShouldBe(12);
        sut.RuntimePauseSeconds.ShouldBe(60);
        _repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void Constructor_ShouldStartTheBrowserCheckTimer()
    {
        Create();

        Timer.IsRunning.ShouldBeTrue();
        Timer.Interval.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Constructor_ShouldEnableTheBrowserActions_UntilTheCheckAnswers()
    {
        _browserCatalog.FindBrowsersAsync().Returns(new TaskCompletionSource<IReadOnlyList<BrowserInfo>>().Task);

        ViewModelRestarterProperties sut = Create();

        sut.DeleteBrowserContentCommandIsEnabled.ShouldBeTrue();
        sut.InstallEVisitorAddOnCommandIsEnabled.ShouldBeTrue();
        sut.IsNoBrowserInstalledSectionVisible.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_ShouldStartWithAnEmptyUsernameInput()
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Username = "SurfUser" });

        sut.Username.ShouldBeEmpty();
        sut.AddEVisitorUsernameCommand.CanExecute(null).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 2)]
    public void ActiveAutomationCount_ShouldCountTheSwitchedOnAutomations(bool startWithProgram, bool checkAlive, int expectedCount)
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Browser = new BrowserSettings { StartBrowserWithProgrammStart = startWithProgram, CheckBrowserAliveRoutine = checkAlive } });

        sut.ActiveAutomationCount.ShouldBe(expectedCount);
    }

    [Fact]
    public void TogglingTheAutomations_ShouldStoreThem()
    {
        ViewModelRestarterProperties sut = Create();

        sut.StartBrowserWithProgramStart = true;
        sut.CheckBrowserIsAliveIsOn = true;

        _repository.Stored.Browser.StartBrowserWithProgrammStart.ShouldBeTrue();
        _repository.Stored.Browser.CheckBrowserAliveRoutine.ShouldBeTrue();
    }

    [Theory]
    [InlineData(30, 30)]
    [InlineData(99, 60)]
    [InlineData(5, 20)]
    public void ChangingThePause_ShouldStoreItWithinTheAllowedRange(int requestedSeconds, int expectedSeconds)
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Browser = new BrowserSettings { RuntimePauseSeconds = 40 } });

        sut.RuntimePauseSeconds = requestedSeconds;

        sut.RuntimePauseSeconds.ShouldBe(expectedSeconds);
        _repository.Stored.Browser.RuntimePauseSeconds.ShouldBe(expectedSeconds);
    }

    [Fact]
    public void SelectingACleanupInterval_ShouldScheduleTheCleanup()
    {
        ViewModelRestarterProperties sut = Create();

        sut.SelectedDeleteBrowserCacheOption = sut.BrowserDeleteCacheOptionList.Single(option => option.Days == 7);

        _repository.Stored.Browser.DeleteBrowserCacheIntervalDays.ShouldBe(7);
        _repository.Stored.Browser.NextBrowserDeleteCacheDate.ShouldBe(new DateTime(2026, 3, 17));
    }

    [Fact]
    public void Tick_ShouldHideTheBrowserActions_WhenNoBrowserIsInstalledAnyMore()
    {
        ViewModelRestarterProperties sut = Create();
        SetInstalledBrowser(false);

        Timer.Fire();

        sut.IsNoBrowserInstalledSectionVisible.ShouldBeTrue();
        sut.DeleteBrowserContentCommandIsEnabled.ShouldBeFalse();
        sut.InstallEVisitorAddOnCommandIsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void Tick_ShouldCheckOnEveryTick()
    {
        ViewModelRestarterProperties sut = Create();
        SetInstalledBrowser(false);
        Timer.Fire();
        SetInstalledBrowser(true);

        Timer.Fire();

        sut.IsNoBrowserInstalledSectionVisible.ShouldBeFalse();
        _browserCatalog.Received(3).FindBrowsersAsync();
    }

    [Fact]
    public void Tick_ShouldBeSkipped_WhileThePreviousCheckRuns()
    {
        ViewModelRestarterProperties sut = Create();
        TaskCompletionSource<IReadOnlyList<BrowserInfo>> pendingCheck = new();
        _browserCatalog.FindBrowsersAsync().Returns(pendingCheck.Task);
        Timer.Fire();

        Timer.Fire();

        _browserCatalog.Received(2).FindBrowsersAsync();
        pendingCheck.SetResult(new List<BrowserInfo>());
        sut.IsNoBrowserInstalledSectionVisible.ShouldBeTrue();

        Timer.Fire();

        _browserCatalog.Received(3).FindBrowsersAsync();
    }

    [Fact]
    public void Dispose_ShouldStopTheChecksAndIgnoreLaterSettingsChanges()
    {
        ViewModelRestarterProperties sut = Create(new AppConfig { Username = "OldUser" });

        sut.Dispose();
        _store.Update(config => config with { Username = "NewUser" });

        Timer.IsRunning.ShouldBeFalse();
        sut.SavedUsername.ShouldBe("OldUser");
    }

    [Fact]
    public void RegisterToEVisitor_ShouldOpenTheRegistrationPage()
    {
        ViewModelRestarterProperties sut = Create();

        sut.RegisterToEVisitorCommand.Execute(null);

        _urlLauncher.Received(1).OpenUrl("https://www.ebesucher.de/");
    }

    [Fact]
    public async Task DialogCommands_ShouldOpenTheirDialogs()
    {
        ViewModelRestarterProperties sut = Create();

        await sut.OpenStartupBoostDialogCommand.ExecuteAsync(null);
        await sut.ShowBrowserDeleteContentCommand.ExecuteAsync(null);
        await sut.ShowInstallAddOnDialogCommand.ExecuteAsync(null);
        await sut.ShowInstallAddOnInfoDialogCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowTurnOffEdgeStartupBoostDialogAsync();
        await _dialogService.Received(1).ShowDeleteBrowserContentDialogAsync();
        await _dialogService.Received(1).ShowInstallAddOnDialogAsync();
        await _dialogService.Received(1).ShowInstallAddOnInfoDialogAsync();
    }
}
