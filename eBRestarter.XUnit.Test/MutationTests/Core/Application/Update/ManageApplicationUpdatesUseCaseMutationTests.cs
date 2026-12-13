using NSubstitute;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.Ports.Outbound;
using eBRestarter.Application.Update.UseCases;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Update;

/// <summary>
/// The update port is a substitute, so nothing is downloaded or installed.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ManageApplicationUpdatesUseCaseMutationTests
{
    private readonly IOutboundPortUpdate _updates = Substitute.For<IOutboundPortUpdate>();
    private readonly IOutboundPortAppVersionInfoProvider _version = Substitute.For<IOutboundPortAppVersionInfoProvider>();
    private readonly ManageApplicationUpdatesUseCase _sut;

    public ManageApplicationUpdatesUseCaseMutationTests()
    {
        _sut = new ManageApplicationUpdatesUseCase(_updates, _version);
    }

    [Theory]
    [InlineData(true, "2.1.0", false)]
    [InlineData(false, "2.0.0", false)]
    [InlineData(false, "", true)]
    public async Task CheckForUpdatesAsync_ShouldReportAvailabilityLatestVersionAndFailure(bool available, string latestVersion, bool failed)
    {
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>())
            .Returns(new UpdateInfo { IsUpdateAvailable = available, LatestVersion = latestVersion, CheckFailed = failed });

        CheckUpdateResponse response = await _sut.CheckForUpdatesAsync();

        response.ShouldBe(new CheckUpdateResponse(available, latestVersion, failed));
    }

    [Theory]
    [InlineData(UpdateInstallOutcome.Installed)]
    [InlineData(UpdateInstallOutcome.DownloadRejected)]
    [InlineData(UpdateInstallOutcome.InstallerNotCompleted)]
    public async Task PerformUpdateAsync_ShouldInstallTheAvailableUpdate_AndReportHowItEnded(UpdateInstallOutcome installOutcome)
    {
        UpdateInfo update = new() { IsUpdateAvailable = true, LatestVersion = "2.1.0" };
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(update);
        _updates.DownloadAndInstallAsync(update, Arg.Any<CancellationToken>()).Returns(installOutcome);

        UpdateInstallOutcome outcome = await _sut.PerformUpdateAsync();

        outcome.ShouldBe(installOutcome);
        await _updates.Received(1).DownloadAndInstallAsync(update, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PerformUpdateAsync_ShouldInstallNothing_WhenNoUpdateIsAvailable()
    {
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(new UpdateInfo { IsUpdateAvailable = false });

        UpdateInstallOutcome outcome = await _sut.PerformUpdateAsync();

        outcome.ShouldBe(UpdateInstallOutcome.NoUpdateAvailable);
        await _updates.DidNotReceiveWithAnyArgs().DownloadAndInstallAsync(default!, default);
    }

    // A failed check cannot be trusted, not even an available update that it may report.
    [Fact]
    public async Task PerformUpdateAsync_ShouldInstallNothing_WhenTheCheckFails()
    {
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(new UpdateInfo { CheckFailed = true, IsUpdateAvailable = true });

        UpdateInstallOutcome outcome = await _sut.PerformUpdateAsync();

        outcome.ShouldBe(UpdateInstallOutcome.CheckFailed);
        await _updates.DidNotReceiveWithAnyArgs().DownloadAndInstallAsync(default!, default);
    }

    [Fact]
    public void CurrentVersion_ShouldComeFromTheVersionProvider()
    {
        _version.RetrieveAppVersion().Returns("2.0.0");

        _sut.CurrentVersion.ShouldBe("2.0.0");
    }
}
