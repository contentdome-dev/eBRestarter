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

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelRestarterPropertiesTests
{
    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly IUIOptionsProvider _options = Substitute.For<IUIOptionsProvider>();

    public ViewModelRestarterPropertiesTests()
    {
        _browserCatalog.FindBrowsersAsync().Returns(Task.FromResult<IReadOnlyList<BrowserInfo>>(new List<BrowserInfo>()));
        _options.GetBrowserCacheOptions().Returns(new List<BrowserCacheDeleteOption> { new("-", 0), new("7", 7) });
    }

    private (ViewModelRestarterProperties Sut, InMemoryAppConfigRepository Repository, IInboundPortSettingsStore Store) Create(AppConfig config)
    {
        (Application.Settings.BehavioralComponents.Services.SettingsStoreService? store, InMemoryAppConfigRepository? repository) = InMemoryAppConfigRepository.CreateStore(config);

        ViewModelRestarterProperties sut = new(
            _browserCatalog,
            Substitute.For<IDialogService>(),
            NullLogger<ViewModelRestarterProperties>.Instance,
            new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider()),
            store,
            _options,
            new ImmediateUiDispatcher(),
            Substitute.For<IUrlLauncher>());

        return (sut, repository, store);
    }

    [Fact]
    public void Constructor_ShouldNotWriteTheSettings()
    {
        (ViewModelRestarterProperties _, InMemoryAppConfigRepository? repository, IInboundPortSettingsStore _) = Create(new AppConfig { Browser = new BrowserSettings { RuntimeHours = 3, DeleteBrowserCacheIntervalDays = 7 } });

        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void ChangingTheRuntime_ShouldOnlyChangeThatSetting()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository? repository, IInboundPortSettingsStore _) = Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { RuntimeHours = 3, RuntimePauseSeconds = 30 } });

        sut.RuntimeHours = 5;

        repository.Stored.Browser.RuntimeHours.ShouldBe(5);
        repository.Stored.Browser.RuntimePauseSeconds.ShouldBe(30);
        repository.Stored.Username.ShouldBe("SurfUser");
    }

    [Fact]
    public void Runtime_ShouldBeClampedToTheAllowedRange()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository? repository, IInboundPortSettingsStore _) = Create(new AppConfig());

        sut.RuntimeHours = 99;

        sut.RuntimeHours.ShouldBe(ViewModelRestarterProperties.BrowserRuntimeHoursMaximum);
        repository.Stored.Browser.RuntimeHours.ShouldBe(ViewModelRestarterProperties.BrowserRuntimeHoursMaximum);
    }

    [Fact]
    public void NoInstalledBrowser_ShouldShowTheHintAndDisableTheBrowserActions()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository _, IInboundPortSettingsStore _) = Create(new AppConfig());

        sut.IsNoBrowserInstalledSectionVisible.ShouldBeTrue();
        sut.DeleteBrowserContentCommandIsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_ShouldShowTheSavedUsername()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository _, IInboundPortSettingsStore _) = Create(new AppConfig { Username = "SurfUser" });

        sut.SavedUsername.ShouldBe("SurfUser");
        sut.HasSavedUsername.ShouldBeTrue();
    }

    [Fact]
    public void WithoutUsername_ShouldReportTheAccountAsMissing()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository _, IInboundPortSettingsStore _) = Create(new AppConfig());

        sut.HasSavedUsername.ShouldBeFalse();
    }

    [Fact]
    public void SavingAUsername_ShouldStoreAndShowItAndClearTheInput()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository? repository, IInboundPortSettingsStore _) = Create(new AppConfig());
        sut.Username = "SurfUser";

        sut.AddEVisitorUsernameCommand.Execute(null);

        repository.Stored.Username.ShouldBe("SurfUser");
        sut.SavedUsername.ShouldBe("SurfUser");
        sut.Username.ShouldBeEmpty();
    }

    [Fact]
    public void UsernameChangedElsewhere_ShouldRefreshTheSavedUsername()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository _, IInboundPortSettingsStore? store) = Create(new AppConfig { Username = "OldUser" });

        store.Update(config => config with { Username = "NewUser" });

        sut.SavedUsername.ShouldBe("NewUser");
    }

    [Fact]
    public void ActiveAutomationCount_ShouldCountBothSwitchesAndNotifyTheView()
    {
        (ViewModelRestarterProperties? sut, InMemoryAppConfigRepository _, IInboundPortSettingsStore _) = Create(new AppConfig { Browser = new BrowserSettings { StartBrowserWithProgrammStart = true } });
        List<string?> changedProperties = new();
        sut.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        sut.CheckBrowserIsAliveIsOn = true;

        sut.ActiveAutomationCount.ShouldBe(2);
        changedProperties.ShouldContain(nameof(ViewModelRestarterProperties.ActiveAutomationCount));
    }
}
