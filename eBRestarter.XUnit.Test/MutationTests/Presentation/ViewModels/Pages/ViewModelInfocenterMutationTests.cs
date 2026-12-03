using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelInfocenterMutationTests
{
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IInboundPortSystemInformationProvider _systemInformation = Substitute.For<IInboundPortSystemInformationProvider>();
    private readonly IUrlLauncher _urlLauncher = Substitute.For<IUrlLauncher>();

    public ViewModelInfocenterMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
    }

    private ViewModelInfocenter Create() => new(
        Substitute.For<IClipboardService>(),
        _dialogService,
        _localization,
        NullLogger<ViewModelInfocenter>.Instance,
        _systemInformation,
        _urlLauncher);

    private static string[] AllTexts(ViewModelInfocenter sut) =>
        [sut.ProcessorText, sut.GraphicsText, sut.RamText, sut.OsEditionText, sut.OsVersionText, sut.OsBuildText, sut.BrowserText];

    [Fact]
    public void Constructor_ShouldShowLoadingPlaceholders_UntilTheInformationArrives()
    {
        _systemInformation.RetrieveAsync().Returns(new TaskCompletionSource<SystemInformationResponse>().Task);

        var sut = Create();

        AllTexts(sut).ShouldAllBe(text => text == "Infocenter_Loading");
    }

    [Fact]
    public void Constructor_ShouldShowTheSystemInformation()
    {
        _systemInformation.RetrieveAsync().Returns(new SystemInformationResponse("CPU", "GPU", "32 GB", "Windows 11 Pro", "25H2", "26300", "Edge"));

        var sut = Create();

        AllTexts(sut).ShouldBe(new[] { "CPU", "GPU", "32 GB", "Windows 11 Pro", "25H2", "26300", "Edge" });
    }

    [Fact]
    public void Constructor_ShouldShowAFailure_WhenTheInformationCannotBeRead()
    {
        _systemInformation.RetrieveAsync().ThrowsAsync(new InvalidOperationException("WMI unavailable"));

        var sut = Create();

        AllTexts(sut).ShouldAllBe(text => text == "Infocenter_LoadFailed");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenSupportWebsite_ShouldIgnoreAMissingAddress(string? url)
    {
        var sut = Create();

        sut.OpenSupportWebsiteCommand.Execute(url);

        _urlLauncher.DidNotReceiveWithAnyArgs().OpenUrl(default!);
    }

    [Fact]
    public void OpenSupportWebsite_ShouldOpenTheAddress()
    {
        var sut = Create();

        sut.OpenSupportWebsiteCommand.Execute("https://support.example/");

        _urlLauncher.Received(1).OpenUrl("https://support.example/");
    }

    [Fact]
    public async Task ShowAboutInfo_ShouldOpenTheAboutDialog()
    {
        var sut = Create();

        await sut.ShowAboutInfoCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowAboutDialogAsync();
    }
}
