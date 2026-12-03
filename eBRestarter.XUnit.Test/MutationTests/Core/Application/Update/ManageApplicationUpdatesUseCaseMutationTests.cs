using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Update.Ports.Outbound;
using eBRestarter.Core.Application.Update.UseCases;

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
    [InlineData(true, "2.1.0")]
    [InlineData(false, "2.0.0")]
    public async Task CheckForUpdatesAsync_ShouldReportAvailabilityAndLatestVersion(bool available, string latestVersion)
    {
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(new UpdateInfo { IsUpdateAvailable = available, LatestVersion = latestVersion });

        var response = await _sut.CheckForUpdatesAsync();

        response.ShouldBe(new CheckUpdateResponse(available, latestVersion));
    }

    [Fact]
    public async Task PerformUpdateAsync_ShouldInstallTheAvailableUpdate()
    {
        var update = new UpdateInfo { IsUpdateAvailable = true, LatestVersion = "2.1.0" };
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(update);

        await _sut.PerformUpdateAsync();

        await _updates.Received(1).DownloadAndInstallAsync(update, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PerformUpdateAsync_ShouldInstallNothing_WhenNoUpdateIsAvailable()
    {
        _updates.CheckForUpdateAsync(Arg.Any<CancellationToken>()).Returns(new UpdateInfo { IsUpdateAvailable = false });

        await _sut.PerformUpdateAsync();

        await _updates.DidNotReceiveWithAnyArgs().DownloadAndInstallAsync(default!, default);
    }

    [Fact]
    public void CurrentVersion_ShouldComeFromTheVersionProvider()
    {
        _version.RetrieveAppVersion().Returns("2.0.0");

        _sut.CurrentVersion.ShouldBe("2.0.0");
    }
}
