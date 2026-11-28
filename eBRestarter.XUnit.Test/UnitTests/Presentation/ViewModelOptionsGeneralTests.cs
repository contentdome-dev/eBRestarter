using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Core.Application.AutoLogon.UseCases;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.ComputerRestart.UseCases;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Application.Settings.UseCases;
using eBRestarter.Core.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Core.Application.Update.Ports.Outbound;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelOptionsGeneralTests
{
    private readonly IUIOptionsProvider _options = Substitute.For<IUIOptionsProvider>();
    private readonly IThemeHandler _themeHandler = Substitute.For<IThemeHandler>();

    public ViewModelOptionsGeneralTests()
    {
        _options.GetComputerRestartOptions().Returns(new List<ComputerRestartOption> { new("-", 0) });
        _options.GetAvailableLanguages().Returns(new List<LanguageOption> { new("Deutsch", 0), new("English", 1) });
        _options.GetAvailableThemes().Returns(new List<ThemeOption> { new("Hell", AppTheme.Light), new("Dunkel", AppTheme.Dark) });
    }

    private (ViewModelOptionsGeneral Sut, InMemoryAppConfigRepository Repository) Create(AppConfig config)
    {
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(config);

        var sut = new ViewModelOptionsGeneral(
            Substitute.For<IAppRestarter>(),
            new ConfigureAutoLogonUseCase(
                Substitute.For<IOutboundPortOsAutoLogonRepository>(),
                Substitute.For<IOutboundPortCredentialValidationProvider>(),
                Substitute.For<IOutboundPortApplicationLogger<ConfigureAutoLogonUseCase>>(),
                Substitute.For<IOutboundPortSystemInfoProvider>(),
                Substitute.For<IOutboundPortApplicationValidator<ConfigureAutoLogonRequest>>()),
            Substitute.For<IDialogService>(),
            Substitute.For<ILanguageHandler>(),
            Substitute.For<ILocalizationProvider>(),
            NullLogger<ViewModelOptionsGeneral>.Instance,
            new ManageApplicationUpdatesUseCase(Substitute.For<IOutboundPortUpdate>(), Substitute.For<IOutboundPortAppVersionInfoProvider>()),
            new OpenSettingsFolderUseCase(Substitute.For<IOutboundPortOsAppPathProvider>(), Substitute.For<IOutboundPortOsProcessControl>()),
            new ScheduleComputerRestartUseCase(store, new FakeTimeProvider()),
            store,
            _themeHandler,
            new ToggleAppAutoStartUseCase(store, Substitute.For<IOutboundPortAutoStartRepository>()),
            _options,
            new ImmediateUiDispatcher());

        return (sut, repository);
    }

    [Fact]
    public void Constructor_ShouldSelectTheStoredTheme_WithoutApplyingIt()
    {
        var (sut, _) = Create(new AppConfig { Settings = new GeneralSettings { Theme = "Dark" } });

        sut.SelectedThemeOption.Theme.ShouldBe(AppTheme.Dark);
        _themeHandler.DidNotReceive().SetTheme(Arg.Any<AppTheme>());
    }

    [Fact]
    public void SelectingATheme_ShouldApplyAndStoreIt()
    {
        var (sut, repository) = Create(new AppConfig { Settings = new GeneralSettings { Theme = "Light" } });

        sut.SelectedThemeOption = sut.ThemeList.Single(option => option.Theme == AppTheme.Dark);

        _themeHandler.Received(1).SetTheme(AppTheme.Dark);
        repository.Stored.Settings.Theme.ShouldBe("Dark");
    }
}
