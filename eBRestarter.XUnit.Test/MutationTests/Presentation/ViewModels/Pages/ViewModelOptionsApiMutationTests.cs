using NSubstitute;
using Shouldly;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelOptionsApiMutationTests
{
    private readonly IInboundPortEVisitorAccountService _accountService = Substitute.For<IInboundPortEVisitorAccountService>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    private IInboundPortSettingsStore _store = null!;

    public ViewModelOptionsApiMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
    }

    private ViewModelOptionsApi Create()
    {
        (_store, _) = InMemoryAppConfigRepository.CreateStore(new AppConfig());

        return new ViewModelOptionsApi(_accountService, _dialogService, _localization, _store, new ImmediateUiDispatcher());
    }

    [Fact]
    public async Task RemoveApiCredentials_ShouldRemoveThemAndConfirmIt()
    {
        ViewModelOptionsApi sut = Create();

        await sut.RemoveApiCredentialsCommand.ExecuteAsync(null);

        _accountService.Received(1).RemoveCredentials();
        await _dialogService.Received(1).ShowMessageAsync("Options_RemoveCreds_Title", "Options_RemoveCreds_Message", DialogIcon.Success);
    }

    [Fact]
    public async Task ShowActivateApiDialog_ShouldOpenTheDialog()
    {
        ViewModelOptionsApi sut = Create();

        await sut.ShowActivateApiDialogCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowActivateApiDialogAsync();
    }

    [Fact]
    public void Dispose_ShouldStopFollowingTheSettings()
    {
        ViewModelOptionsApi sut = Create();

        sut.Dispose();
        _store.Update(config => config with { Settings = config.Settings.WithApiCredentials("SurfUser", "secret") });

        sut.IsConnected.ShouldBeFalse();
    }

    [Fact]
    public void AddedCredentials_ShouldShowTheApiAsConnected()
    {
        ViewModelOptionsApi sut = Create();

        _store.Update(config => config with { Settings = config.Settings.WithApiCredentials("SurfUser", "secret") });

        sut.IsConnected.ShouldBeTrue();
        sut.ConnectionLabel.ShouldBe("Options_ApiConnected");
    }
}
