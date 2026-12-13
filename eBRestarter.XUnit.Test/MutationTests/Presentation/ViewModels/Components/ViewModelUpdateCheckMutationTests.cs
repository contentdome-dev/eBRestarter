using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.Ports.Outbound;
using eBRestarter.Application.Update.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

[Trait("Category", "Mutation")]
public sealed class ViewModelUpdateCheckMutationTests
{
    private static readonly UpdateInfo NewerVersion = new() { IsUpdateAvailable = true, LatestVersion = "2.1.0" };

    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IOutboundPortUpdate _updatePort = Substitute.For<IOutboundPortUpdate>();
    private readonly IOutboundPortAppVersionInfoProvider _versionProvider = Substitute.For<IOutboundPortAppVersionInfoProvider>();

    public ViewModelUpdateCheckMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _localization.RetrieveString("About_VersionPrefix").Returns("Version:");
        _localization.RetrieveString("Options_UpdateAvailable").Returns("Version {0} is available");
        _localization.RetrieveString("Options_UpdatePrompt_Message").Returns("{0}. Install now?");
        _versionProvider.RetrieveAppVersion().Returns("2.0.0");
    }

    private ViewModelUpdateCheck Create()
    {
        return new(
            _dialogService,
            _localization,
            NullLogger<ViewModelUpdateCheck>.Instance,
            new ManageApplicationUpdatesUseCase(_updatePort, _versionProvider));
    }

    [Fact]
    public void Constructor_ShouldShowThePrefixedVersionAndNoUpdateMessage()
    {
        ViewModelUpdateCheck sut = Create();

        sut.VersionText.ShouldBe("Version: 2.0.0");
        sut.UpdateMessage.ShouldBeEmpty();
        sut.IsUpdateAvailable.ShouldBeFalse();
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldAnnounceTheNewVersionAndInstallNothing_WhenTheUserDeclines()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion);
        ViewModelUpdateCheck sut = Create();

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        sut.IsUpdateAvailable.ShouldBeTrue();
        sut.UpdateMessage.ShouldBe(string.Format(CultureInfo.CurrentCulture, "Version {0} is available", "2.1.0"));
        await _dialogService.Received(1).ShowConfirmationAsync("Options_UpdateAvailable_Title", sut.UpdateMessage + ". Install now?");
        await _updatePort.DidNotReceive().DownloadAndInstallAsync(Arg.Any<UpdateInfo>());
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldInstallTheUpdate_WhenTheUserAgrees()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion);
        _dialogService.ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(true);
        ViewModelUpdateCheck sut = Create();

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        await _updatePort.Received(1).DownloadAndInstallAsync(NewerVersion);
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldReportThatTheAppIsUpToDate_WhenNoUpdateExists()
    {
        _updatePort.CheckForUpdateAsync().Returns(new UpdateInfo { IsUpdateAvailable = false, LatestVersion = "2.0.0" });
        ViewModelUpdateCheck sut = Create();

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        sut.IsUpdateAvailable.ShouldBeFalse();
        sut.UpdateMessage.ShouldBeEmpty();
        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateNoUpdate_Title", "Options_UpdateNoUpdate_Message", DialogIcon.Information);
        await _dialogService.DidNotReceiveWithAnyArgs().ShowConfirmationAsync(default!, default!);
    }

    [Fact]
    public async Task CheckForUpdates_ShouldClearAnEarlierUpdateMessage_WhenNoUpdateExistsAnyMore()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion, new UpdateInfo { IsUpdateAvailable = false });
        ViewModelUpdateCheck sut = Create();
        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        sut.IsUpdateAvailable.ShouldBeFalse();
        sut.UpdateMessage.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldShowAnError_WhenTheCheckFails()
    {
        _updatePort.CheckForUpdateAsync().ThrowsAsync(new HttpRequestException("offline"));
        ViewModelUpdateCheck sut = Create();

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateError_Title", "Options_UpdateCheckError_Message", DialogIcon.Error);
        sut.IsCheckingForUpdates.ShouldBeFalse();
        sut.CheckForUpdatesCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldShowAnErrorAndKeepTheEarlierResult_WhenTheCheckReportsAFailure()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion, new UpdateInfo { CheckFailed = true });
        ViewModelUpdateCheck sut = Create();
        await sut.CheckForUpdatesCommand.ExecuteAsync(null);
        string earlierMessage = sut.UpdateMessage;

        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateError_Title", "Options_UpdateCheckError_Message", DialogIcon.Error);
        await _dialogService.DidNotReceive().ShowMessageAsync("Options_UpdateNoUpdate_Title", Arg.Any<string>(), Arg.Any<DialogIcon>());
        await _dialogService.Received(1).ShowConfirmationAsync(Arg.Any<string>(), Arg.Any<string>());
        sut.IsUpdateAvailable.ShouldBeTrue();
        sut.UpdateMessage.ShouldBe(earlierMessage);
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckForUpdates_ShouldBlockAnotherCheck_WhileItRuns()
    {
        TaskCompletionSource<UpdateInfo> pendingCheck = new();
        _updatePort.CheckForUpdateAsync().Returns(pendingCheck.Task);
        ViewModelUpdateCheck sut = Create();

        Task running = sut.CheckForUpdatesCommand.ExecuteAsync(null);

        sut.IsCheckingForUpdates.ShouldBeTrue();
        sut.CheckForUpdatesCommand.CanExecute(null).ShouldBeFalse();

        pendingCheck.SetResult(new UpdateInfo { IsUpdateAvailable = false });
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        sut.IsCheckingForUpdates.ShouldBeFalse();
        sut.CheckForUpdatesCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task PerformUpdate_ShouldInstallTheAvailableUpdate_AndMarkTheWorkWhileItRuns()
    {
        TaskCompletionSource<UpdateInfo> pendingCheck = new();
        _updatePort.CheckForUpdateAsync().Returns(pendingCheck.Task);
        ViewModelUpdateCheck sut = Create();

        Task running = sut.PerformUpdateCommand.ExecuteAsync(null);

        sut.IsCheckingForUpdates.ShouldBeTrue();

        pendingCheck.SetResult(NewerVersion);
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        await _updatePort.Received(1).DownloadAndInstallAsync(NewerVersion);
        sut.IsCheckingForUpdates.ShouldBeFalse();
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(UpdateInstallOutcome.DownloadRejected, "Options_UpdateRejected_Message", DialogIcon.Error)]
    [InlineData(UpdateInstallOutcome.InstallerNotCompleted, "Options_UpdateInstallerNotCompleted_Message", DialogIcon.Warning)]
    public async Task PerformUpdate_ShouldExplainWhyTheUpdateWasNotInstalled(UpdateInstallOutcome outcome, string expectedMessage, DialogIcon expectedIcon)
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion);
        _updatePort.DownloadAndInstallAsync(NewerVersion).Returns(outcome);
        ViewModelUpdateCheck sut = Create();

        await sut.PerformUpdateCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateNotInstalled_Title", expectedMessage, expectedIcon);
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }

    [Fact]
    public async Task PerformUpdate_ShouldReportThatTheAppIsUpToDate_WhenTheUpdateIsGoneMeanwhile()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion, new UpdateInfo { IsUpdateAvailable = false });
        ViewModelUpdateCheck sut = Create();
        await sut.CheckForUpdatesCommand.ExecuteAsync(null);

        await sut.PerformUpdateCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateNoUpdate_Title", "Options_UpdateNoUpdate_Message", DialogIcon.Information);
        await _updatePort.DidNotReceiveWithAnyArgs().DownloadAndInstallAsync(default!);
        sut.IsUpdateAvailable.ShouldBeFalse();
        sut.UpdateMessage.ShouldBeEmpty();
    }

    [Fact]
    public async Task PerformUpdate_ShouldShowTheCheckError_WhenTheCheckBeforeTheDownloadFails()
    {
        _updatePort.CheckForUpdateAsync().Returns(new UpdateInfo { CheckFailed = true });
        ViewModelUpdateCheck sut = Create();

        await sut.PerformUpdateCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateError_Title", "Options_UpdateCheckError_Message", DialogIcon.Error);
        await _updatePort.DidNotReceiveWithAnyArgs().DownloadAndInstallAsync(default!);
    }

    [Fact]
    public async Task PerformUpdate_ShouldShowAnError_WhenTheInstallationFails()
    {
        _updatePort.CheckForUpdateAsync().Returns(NewerVersion);
        _updatePort.DownloadAndInstallAsync(Arg.Any<UpdateInfo>()).ThrowsAsync(new IOException("disk full"));
        ViewModelUpdateCheck sut = Create();

        await sut.PerformUpdateCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_UpdateFailed_Title", "Options_UpdateFailed_Message", DialogIcon.Error);
        sut.IsCheckingForUpdates.ShouldBeFalse();
    }
}
