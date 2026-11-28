using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelOptionsApiTests
{
    private static readonly GeneralSettings ConnectedSettings = new() { ApiUsername = "SurfUser", ApiKey = "secret" };

    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    public ViewModelOptionsApiTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
    }

    private (ViewModelOptionsApi Sut, SettingsStoreService Store) Create(AppConfig config)
    {
        var (store, _) = InMemoryAppConfigRepository.CreateStore(config);

        var sut = new ViewModelOptionsApi(
            Substitute.For<IInboundPortEVisitorAccountService>(),
            Substitute.For<IDialogService>(),
            _localization,
            store,
            new ImmediateUiDispatcher());

        return (sut, store);
    }

    [Fact]
    public void Constructor_ShouldShowTheStoredConnection()
    {
        var (sut, _) = Create(new AppConfig { Settings = ConnectedSettings });

        sut.IsConnected.ShouldBeTrue();
        sut.ConnectionLabel.ShouldBe("Options_ApiConnected");
        sut.ConnectionSeverity.ShouldBe(NoticeSeverity.Success);
    }

    [Fact]
    public void RemovedCredentials_ShouldShowTheApiAsNotConnected()
    {
        var (sut, store) = Create(new AppConfig { Settings = ConnectedSettings });

        store.Update(config => config with { Settings = config.Settings with { ApiUsername = string.Empty, ApiKey = string.Empty } });

        sut.IsConnected.ShouldBeFalse();
        sut.ConnectionLabel.ShouldBe("Options_ApiNotConnected");
        sut.ConnectionSeverity.ShouldBe(NoticeSeverity.Informational);
    }
}
