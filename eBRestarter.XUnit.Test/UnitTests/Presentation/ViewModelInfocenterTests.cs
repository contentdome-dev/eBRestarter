using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public sealed class ViewModelInfocenterTests
{
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IInboundPortSystemInformationProvider _systemInformation = Substitute.For<IInboundPortSystemInformationProvider>();

    public ViewModelInfocenterTests()
    {
        _clipboard.TrySetText(Arg.Any<string>()).Returns(true);
        _localization.RetrieveString("Infocenter_ProcessorPrefix").Returns("Processor:");
        _localization.RetrieveString("Infocenter_GraphicsPrefix").Returns("Graphics Card:");
        _localization.RetrieveString("Infocenter_RamPrefix").Returns("Installed RAM:");
        _localization.RetrieveString("Infocenter_EditionPrefix").Returns("Edition:");
        _localization.RetrieveString("Infocenter_VersionPrefix").Returns("Version:");
        _localization.RetrieveString("Infocenter_BuildPrefix").Returns("OS Build:");
        _localization.RetrieveString("Infocenter_BrowserPrefix").Returns("Default Browser:");

        _systemInformation.RetrieveAsync().Returns(Task.FromResult(new SystemInformationResponse(
            "AMD Ryzen 7 7800X3D",
            "NVIDIA GeForce RTX 4070",
            "32 GB",
            "Windows 11 Pro",
            "25H2",
            "26300.1000",
            "Microsoft Edge")));
    }

    private ViewModelInfocenter Create()
    {
        return new(
            _clipboard,
            _dialogService,
            _localization,
            NullLogger<ViewModelInfocenter>.Instance,
            _systemInformation,
            Substitute.For<IUrlLauncher>());
    }

    [Fact]
    public void CopyHardware_ShouldPutOneLabeledLinePerComponentOnTheClipboard()
    {
        ViewModelInfocenter sut = Create();

        sut.CopyHardwareCommand.Execute(null);

        _clipboard.Received(1).TrySetText(string.Join(
            Environment.NewLine,
            "Processor: AMD Ryzen 7 7800X3D",
            "Graphics Card: NVIDIA GeForce RTX 4070",
            "Installed RAM: 32 GB"));
    }

    [Fact]
    public void CopyWindows_ShouldIncludeTheDefaultBrowser()
    {
        ViewModelInfocenter sut = Create();

        sut.CopyWindowsCommand.Execute(null);

        _clipboard.Received(1).TrySetText(string.Join(
            Environment.NewLine,
            "Edition: Windows 11 Pro",
            "Version: 25H2",
            "OS Build: 26300.1000",
            "Default Browser: Microsoft Edge"));
    }

    [Fact]
    public async Task Copy_ShouldTellTheUser_WhenTheClipboardStaysBusy()
    {
        _clipboard.TrySetText(Arg.Any<string>()).Returns(false);
        _localization.RetrieveString("General_Error").Returns("Error");
        _localization.RetrieveString("General_CopyFailed").Returns("Copy failed");
        ViewModelInfocenter sut = Create();

        await sut.CopyHardwareCommand.ExecuteAsync(null);
        await sut.CopyWindowsCommand.ExecuteAsync(null);

        await _dialogService.Received(2).ShowMessageAsync("Error", "Copy failed", DialogIcon.Error);
    }

    [Fact]
    public async Task Copy_ShouldShowNoMessage_WhenTheTextWasCopied()
    {
        ViewModelInfocenter sut = Create();

        await sut.CopyHardwareCommand.ExecuteAsync(null);

        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }
}
