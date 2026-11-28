using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.Cleanup.UseCases;
using eBRestarter.Core.Domain.ValueObjects;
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

    private (ViewModelRestarterProperties Sut, InMemoryAppConfigRepository Repository) Create(AppConfig config)
    {
        var (store, repository) = InMemoryAppConfigRepository.CreateStore(config);

        var sut = new ViewModelRestarterProperties(
            _browserCatalog,
            Substitute.For<IDialogService>(),
            NullLogger<ViewModelRestarterProperties>.Instance,
            new ScheduleBrowserCleanupUseCase(store, new FakeTimeProvider()),
            store,
            _options,
            new ImmediateUiDispatcher(),
            Substitute.For<IUrlLauncher>());

        return (sut, repository);
    }

    [Fact]
    public void Constructor_ShouldNotWriteTheSettings()
    {
        var (_, repository) = Create(new AppConfig { Browser = new BrowserSettings { RuntimeHours = 3, DeleteBrowserCacheIntervalDays = 7 } });

        repository.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void ChangingTheRuntime_ShouldOnlyChangeThatSetting()
    {
        var (sut, repository) = Create(new AppConfig { Username = "SurfUser", Browser = new BrowserSettings { RuntimeHours = 3, RuntimePauseSeconds = 30 } });

        sut.RuntimeHours = 5;

        repository.Stored.Browser.RuntimeHours.ShouldBe(5);
        repository.Stored.Browser.RuntimePauseSeconds.ShouldBe(30);
        repository.Stored.Username.ShouldBe("SurfUser");
    }

    [Fact]
    public void Runtime_ShouldBeClampedToTheAllowedRange()
    {
        var (sut, repository) = Create(new AppConfig());

        sut.RuntimeHours = 99;

        sut.RuntimeHours.ShouldBe(ViewModelRestarterProperties.BrowserRuntimeHoursMaximum);
        repository.Stored.Browser.RuntimeHours.ShouldBe(ViewModelRestarterProperties.BrowserRuntimeHoursMaximum);
    }

    [Fact]
    public void NoInstalledBrowser_ShouldShowTheHintAndDisableTheBrowserActions()
    {
        var (sut, _) = Create(new AppConfig());

        sut.IsNoBrowserInstalledSectionVisible.ShouldBeTrue();
        sut.DeleteBrowserContentCommandIsEnabled.ShouldBeFalse();
    }
}
