using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.AutoLogon.UseCases;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.ComputerRestart.UseCases;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Application.Settings.UseCases;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelOptionsGeneralMutationTests
{
    private readonly IAppRestarter _appRestarter = Substitute.For<IAppRestarter>();
    private readonly IOutboundPortOsAutoLogonRepository _autoLogon = Substitute.For<IOutboundPortOsAutoLogonRepository>();
    private readonly IOutboundPortCredentialValidationProvider _credentials = Substitute.For<IOutboundPortCredentialValidationProvider>();
    private readonly IOutboundPortAutoStartRepository _autoStart = Substitute.For<IOutboundPortAutoStartRepository>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILanguageHandler _languageHandler = Substitute.For<ILanguageHandler>();
    private readonly FakeLogger<ViewModelOptionsGeneral> _logger = new();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IUIOptionsProvider _options = Substitute.For<IUIOptionsProvider>();
    private readonly IOutboundPortSystemInfoProvider _systemInfo = Substitute.For<IOutboundPortSystemInfoProvider>();
    private readonly IThemeHandler _themeHandler = Substitute.For<IThemeHandler>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 9, 30, 0, TimeSpan.Zero));
    private readonly IOutboundPortApplicationValidator<ConfigureAutoLogonRequest> _validator = Substitute.For<IOutboundPortApplicationValidator<ConfigureAutoLogonRequest>>();

    private InMemoryAppConfigRepository _repository = null!;
    private IInboundPortSettingsStore _store = null!;

    public ViewModelOptionsGeneralMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _localization.RetrieveString("Options_RestartStatus_Scheduled").Returns("Restart on {0} at {1}");
        _options.GetComputerRestartOptions().Returns(new List<ComputerRestartOption> { new("Off", 0), new("Daily", 1), new("3 days", 3), new("7 days", 7) });
        _options.GetAvailableLanguages().Returns(new List<LanguageOption> { new("Deutsch", 0), new("English", 1) });
        _options.GetAvailableThemes().Returns(new List<ThemeOption> { new("Light", AppTheme.Light), new("Dark", AppTheme.Dark) });
        _languageHandler.CurrentLanguageCode.Returns("de-DE");
        _validator.Validate(Arg.Any<ConfigureAutoLogonRequest>()).Returns(ValidationResult.Success());
        _systemInfo.IsUserAdministrator().Returns(true);
    }

    private ViewModelOptionsGeneral Create(AppConfig? config = null, IUiDispatcher? dispatcher = null)
    {
        (_store, _repository) = InMemoryAppConfigRepository.CreateStore(config ?? new AppConfig());

        return new ViewModelOptionsGeneral(
            _appRestarter,
            new ConfigureAutoLogonUseCase(
                _autoLogon,
                _credentials,
                NullLogger<ConfigureAutoLogonUseCase>.Instance,
                _systemInfo,
                _validator),
            _dialogService,
            _languageHandler,
            _localization,
            _logger,
            new OpenSettingsFolderUseCase(Substitute.For<IOutboundPortOsAppPathProvider>(), Substitute.For<IOutboundPortOsProcessControl>()),
            new ScheduleComputerRestartUseCase(_store, _time),
            _store,
            _themeHandler,
            new ToggleAppAutoStartUseCase(_store, _autoStart),
            _options,
            dispatcher ?? new ImmediateUiDispatcher());
    }

    private static AppConfig WithRestart(int intervalDays, int hour, DateTime? nextRestart) => new()
    {
        Computer = new ComputerRestartSettings { ComputerRestartIntervalDays = intervalDays, RestartClockTime = hour, NextRestartDate = nextRestart },
    };

    [Fact]
    public void Constructor_ShouldSelectTheStoredOptions()
    {
        ViewModelOptionsGeneral sut = Create(new AppConfig
        {
            Computer = new ComputerRestartSettings { ComputerRestartIntervalDays = 7, RestartClockTime = 4 },
            Settings = new GeneralSettings { Language = 1 },
        });

        sut.SelectedComputerRestartOption.Days.ShouldBe(7);
        sut.SelectedLanguageOption.Index.ShouldBe(1);
        sut.ComputerRestartClockTime.ShouldBe(4);
    }

    [Fact]
    public void Constructor_ShouldSelectTheFirstOptions_WhenTheStoredValuesAreNotOffered()
    {
        _options.GetAvailableThemes().Returns(new List<ThemeOption> { new("Light", AppTheme.Light) });

        ViewModelOptionsGeneral sut = Create(new AppConfig
        {
            Computer = new ComputerRestartSettings { ComputerRestartIntervalDays = 5 },
            Settings = new GeneralSettings { Language = 7, Theme = "Dark" },
        });

        sut.SelectedComputerRestartOption.Days.ShouldBe(0);
        sut.SelectedLanguageOption.Index.ShouldBe(0);
        sut.SelectedThemeOption.Theme.ShouldBe(AppTheme.Light);
    }

    [Fact]
    public void Constructor_ShouldNeitherWriteTheSettingsNorChangeTheLanguage()
    {
        Create(new AppConfig { Settings = new GeneralSettings { Language = 1 } });

        _repository.SaveCount.ShouldBe(0);
        _dialogService.DidNotReceiveWithAnyArgs().ShowConfirmationAsync(default!, default!, default, default);
    }

    [Fact]
    public void Constructor_ShouldShowTheScheduledRestart()
    {
        using CultureScope culture = CultureScope.Invariant();

        ViewModelOptionsGeneral sut = Create(WithRestart(3, 4, new DateTime(2026, 3, 13, 4, 0, 0)));

        sut.IsRestartSliderVisible.ShouldBeTrue();
        sut.RestartStatusText.ShouldBe("Restart on 03/13/2026 at 04");
    }

    [Fact]
    public void Constructor_ShouldShowThatNoRestartIsScheduled()
    {
        ViewModelOptionsGeneral sut = Create(WithRestart(0, 4, null));

        sut.IsRestartSliderVisible.ShouldBeFalse();
        sut.RestartStatusText.ShouldBe("Options_RestartStatus_None");
    }

    [Fact]
    public void Constructor_ShouldShowTheAutostartStateOfWindows_WithoutChangingIt()
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(true);

        ViewModelOptionsGeneral sut = Create();

        sut.StartWithWindows.ShouldBeTrue();
        _autoStart.DidNotReceive().EnableAutoStartAsync();
        _autoStart.DidNotReceive().DisableAutoStartAsync();
    }

    [Fact]
    public void SelectingATheme_ShouldWork_WhileTheAutostartStateIsStillLoading()
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(new TaskCompletionSource<bool>().Task);
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { Theme = "Dark" } });

        sut.SelectedThemeOption = sut.ThemeList.Single(option => option.Theme == AppTheme.Light);

        _themeHandler.Received(1).SetTheme(AppTheme.Light);
        _repository.Stored.Settings.Theme.ShouldBe("Light");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToggleStartWithWindows_ShouldChangeTheAutostart(bool enable)
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(!enable);
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { StartWithWindows = !enable } });

        sut.StartWithWindows = enable;

        _autoStart.Received(enable ? 1 : 0).EnableAutoStartAsync();
        _autoStart.Received(enable ? 0 : 1).DisableAutoStartAsync();
        _repository.Stored.Settings.StartWithWindows.ShouldBe(enable);
    }

    [Fact]
    public void ChangingTheRestartHour_ShouldRescheduleTheRestart()
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelOptionsGeneral sut = Create(WithRestart(3, 4, new DateTime(2026, 3, 13, 4, 0, 0)));

        sut.ComputerRestartClockTime = 5;

        _repository.Stored.Computer.RestartClockTime.ShouldBe(5);
        _repository.Stored.Computer.NextRestartDate.ShouldBe(new DateTime(2026, 3, 13, 5, 0, 0));
        sut.RestartStatusText.ShouldBe("Restart on 03/13/2026 at 05");
    }

    [Theory]
    [InlineData(30, 23)]
    [InlineData(0, 1)]
    public void ChangingTheRestartHour_ShouldClampItAndSaveItOnce(int requestedHour, int expectedHour)
    {
        ViewModelOptionsGeneral sut = Create(WithRestart(3, 4, new DateTime(2026, 3, 13, 4, 0, 0)));

        sut.ComputerRestartClockTime = requestedHour;

        sut.ComputerRestartClockTime.ShouldBe(expectedHour);
        _repository.Stored.Computer.RestartClockTime.ShouldBe(expectedHour);
        _repository.SaveCount.ShouldBe(1);
    }

    [Fact]
    public void SelectingARestartInterval_ShouldScheduleTheRestartAndShowIt()
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelOptionsGeneral sut = Create(WithRestart(0, 4, null));

        sut.SelectedComputerRestartOption = sut.ComputerRestartList.Single(option => option.Days == 3);

        _repository.Stored.Computer.ComputerRestartIntervalDays.ShouldBe(3);
        sut.IsRestartSliderVisible.ShouldBeTrue();
        sut.RestartStatusText.ShouldBe("Restart on 03/13/2026 at 04");
    }

    [Fact]
    public void SelectingARestartInterval_ShouldShowTheScheduleBeforeTheSettingsNotificationArrives()
    {
        using CultureScope culture = CultureScope.Invariant();
        QueueingUiDispatcher dispatcher = new();
        ViewModelOptionsGeneral sut = Create(WithRestart(0, 4, null), dispatcher);

        sut.SelectedComputerRestartOption = sut.ComputerRestartList.Single(option => option.Days == 3);

        sut.RestartStatusText.ShouldBe("Restart on 03/13/2026 at 04");
    }

    [Fact]
    public void ScheduleChangedElsewhere_ShouldUpdateTheRestartStatus()
    {
        using CultureScope culture = CultureScope.Invariant();
        ViewModelOptionsGeneral sut = Create(WithRestart(0, 4, null));

        _store.Update(config => config with { Computer = new ComputerRestartSettings { ComputerRestartIntervalDays = 1, RestartClockTime = 6, NextRestartDate = new DateTime(2026, 3, 11, 6, 0, 0) } });

        sut.IsRestartSliderVisible.ShouldBeTrue();
        sut.RestartStatusText.ShouldBe("Restart on 03/11/2026 at 06");
    }

    [Fact]
    public void ScheduleChangedElsewhere_ShouldBeIgnored_AfterDispose()
    {
        ViewModelOptionsGeneral sut = Create(WithRestart(0, 4, null));
        sut.Dispose();

        _store.Update(config => config with { Computer = new ComputerRestartSettings { ComputerRestartIntervalDays = 1, RestartClockTime = 6, NextRestartDate = new DateTime(2026, 3, 11, 6, 0, 0) } });

        sut.RestartStatusText.ShouldBe("Options_RestartStatus_None");
    }

    [Fact]
    public void SelectingTheLightTheme_ShouldStoreTheLightTheme()
    {
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { Theme = "Dark" } });

        sut.SelectedThemeOption = sut.ThemeList.Single(option => option.Theme == AppTheme.Light);

        _repository.Stored.Settings.Theme.ShouldBe("Light");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void SelectingALanguage_ShouldStoreItForTheNextStartAndOfferARestart(int index)
    {
        _languageHandler.CurrentLanguageCode.Returns(index == 0 ? "en-US" : "de-DE");
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { Language = 1 - index } });

        sut.SelectedLanguageOption = sut.LanguageList.Single(option => option.Index == index);

        _repository.Stored.Settings.Language.ShouldBe(index);
        _dialogService.Received(1).ShowConfirmationAsync("Options_LanguageChanged_Restart_Title", "Options_LanguageChanged_Restart_Message");
    }

    [Fact]
    public void SelectingALanguage_ShouldNotOfferARestart_WhenTheLanguageCannotBeSaved()
    {
        _languageHandler.CurrentLanguageCode.Returns("de-DE");
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { Language = 0 } });
        _repository.FailSaves = true;

        sut.SelectedLanguageOption = sut.LanguageList.Single(option => option.Index == 1);

        _dialogService.DidNotReceiveWithAnyArgs().ShowConfirmationAsync(default!, default!, default, default);
        _appRestarter.DidNotReceive().TryRestart();
        _logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public void SelectingTheCurrentLanguage_ShouldOnlyStoreIt()
    {
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { Language = 1 } });

        sut.SelectedLanguageOption = sut.LanguageList.Single(option => option.Index == 0);

        _repository.Stored.Settings.Language.ShouldBe(0);
        _dialogService.DidNotReceiveWithAnyArgs().ShowConfirmationAsync(default!, default!, default, default);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void SelectingALanguage_ShouldRestartTheApp_OnlyWhenTheUserAgrees(bool restartNow, int expectedRestarts)
    {
        _dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(restartNow);
        ViewModelOptionsGeneral sut = Create();

        sut.SelectedLanguageOption = sut.LanguageList.Single(option => option.Index == 1);

        _appRestarter.Received(expectedRestarts).TryRestart();
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void SelectingALanguage_ShouldReportARefusedRestart(bool restarted, int expectedMessages)
    {
        _dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(true);
        _appRestarter.TryRestart().Returns(restarted);
        ViewModelOptionsGeneral sut = Create();

        sut.SelectedLanguageOption = sut.LanguageList.Single(option => option.Index == 1);

        _dialogService.Received(expectedMessages).ShowMessageAsync("Options_LanguageChanged_Restart_Title", "Options_RestartFailed_Message", DialogIcon.Warning);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldDoNothing_WhenTheDialogIsCanceled()
    {
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns((AutoLogonDialogResult?)null);
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        _autoLogon.DidNotReceive().DisableAutoLogon();
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldConfirmADeactivation()
    {
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(AutoLogonDialogResult.Deactivate());
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        _autoLogon.Received(1).DisableAutoLogon();
        await _dialogService.Received(1).ShowMessageAsync("General_Info", "Options_AutoLogon_Deactivated", DialogIcon.Information);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldConfirmAnActivation_WithTheSuccessIcon()
    {
        _credentials.ValidateCredentials("Surf", "PC", "secret").Returns(true);
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(AutoLogonDialogResult.Save(new AutoLogonCredentials("Surf", "PC", "secret")));
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        _autoLogon.Received(1).EnableAutoLogon("Surf", "PC", "secret");
        await _dialogService.Received(1).ShowMessageAsync("General_Success", "Options_AutoLogon_Success", DialogIcon.Success);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldReportInvalidCredentials_WithTheErrorIcon()
    {
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(AutoLogonDialogResult.Save(new AutoLogonCredentials("Surf", "PC", "wrong")));
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        _autoLogon.DidNotReceiveWithAnyArgs().EnableAutoLogon(default!, default!, default!);
        await _dialogService.Received(1).ShowMessageAsync("General_Error", "Options_AutoLogon_ValidationError", DialogIcon.Error);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldReportADomainError_WithTheErrorIcon()
    {
        _credentials.ValidateCredentials(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => throw new DomainControllerUnreachableException("The domain controller cannot be reached."));
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(AutoLogonDialogResult.Save(new AutoLogonCredentials("Surf", "DOMAIN", "secret")));
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("General_Error", "Options_AutoLogon_DomainError", DialogIcon.Error);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldReportTheWindowsHelloBlock_WithTheErrorIcon()
    {
        _autoLogon.IsPasswordlessAuthEnabled().Returns(true);
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(AutoLogonDialogResult.Save(new AutoLogonCredentials("Surf", "PC", "secret")));
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync(
            "Options_AutoLogon_WindowsHelloErrorTitle", "Options_AutoLogon_WindowsHelloErrorMessage", DialogIcon.Error);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldReportAnUnexpectedError_WithTheErrorIcon()
    {
        _autoLogon.When(repository => repository.DisableAutoLogon()).Do(_ => throw new UnauthorizedAccessException());
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(AutoLogonDialogResult.Deactivate());
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("General_Error", "General_UnexpectedErrorSeeLog", DialogIcon.Error);
    }

    [Fact]
    public async Task ConfigureAutoLogon_ShouldReportMissingAdministratorRights()
    {
        _systemInfo.IsUserAdministrator().Returns(false);
        _dialogService.ShowAutoLogonDialogAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(AutoLogonDialogResult.Deactivate());
        ViewModelOptionsGeneral sut = Create();

        await sut.ConfigureAutoLogonCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("General_Error", "Options_AdminRequired", DialogIcon.Error);
    }

    [Fact]
    public void ToggleStartWithWindows_ShouldShowOff_WhenTheTaskManagerKeepsTheAutostartOff()
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(false);
        ViewModelOptionsGeneral sut = Create();

        sut.StartWithWindows = true;

        sut.StartWithWindows.ShouldBeFalse();
        _autoStart.Received(1).EnableAutoStartAsync();
        _dialogService.Received(1).ShowMessageAsync("General_Info", "Options_AutoStartDisabledInTaskManager", DialogIcon.Information);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToggleStartWithWindows_ShouldReturnTheSwitch_WhenWindowsRefusesTheChange(bool enable)
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(!enable);
        _autoStart.EnableAutoStartAsync().Returns(Task.FromException(new InvalidOperationException("denied")));
        _autoStart.DisableAutoStartAsync().Returns(Task.FromException(new InvalidOperationException("denied")));
        ViewModelOptionsGeneral sut = Create(new AppConfig { Settings = new GeneralSettings { StartWithWindows = !enable } });

        sut.StartWithWindows = enable;

        sut.StartWithWindows.ShouldBe(!enable);
        _dialogService.Received(1).ShowMessageAsync("General_Error", "Options_AutoStartFailed", DialogIcon.Error);
    }

    [Fact]
    public void ToggleStartWithWindows_ShouldKeepTheSwitch_AndLeaveTheMessageToTheSettingsStore_WhenTheSettingIsNotSaved()
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(false);
        ViewModelOptionsGeneral sut = Create();
        _repository.FailSaves = true;

        sut.StartWithWindows = true;

        sut.StartWithWindows.ShouldBeTrue();
        _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public void ToggleStartWithWindows_ShouldShowNoMessage_WhenWindowsStartsTheAppAsChosen()
    {
        _autoStart.IsAutoStartEnabledAsync().Returns(false, true);
        ViewModelOptionsGeneral sut = Create();

        sut.StartWithWindows = true;

        sut.StartWithWindows.ShouldBeTrue();
        _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }
}
