using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Update.Ports.Outbound;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Dialogs;

[Trait("Category", "Mutation")]
public sealed class ViewModelAboutMutationTests
{
    private readonly IIconCreditProvider _iconCredits = Substitute.For<IIconCreditProvider>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IOutboundPortAppVersionInfoProvider _versionProvider = Substitute.For<IOutboundPortAppVersionInfoProvider>();

    public ViewModelAboutMutationTests()
    {
        _localization.RetrieveString("About_VersionPrefix").Returns("Version:");
        _versionProvider.RetrieveAppVersion().Returns("2.0.0.0");
        _iconCredits.GetIconCredits().Returns(new List<IconCredit>());
    }

    private ViewModelAbout Create() => new(
        new ManageApplicationUpdatesUseCase(Substitute.For<IOutboundPortUpdate>(), _versionProvider),
        _iconCredits,
        _localization);

    [Fact]
    public void Constructor_ShouldShowThePrefixedAppVersion()
    {
        var sut = Create();

        sut.AppVersion.ShouldBe("Version: 2.0.0.0");
    }

    [Fact]
    public void Constructor_ShouldListEveryIconCredit()
    {
        var credits = new List<IconCredit>
        {
            new() { IconCreator = "Brave: Font Awesome" },
            new() { IconCreator = "Vivaldi: Vivaldi Technologies" },
        };
        _iconCredits.GetIconCredits().Returns(credits);

        var sut = Create();

        sut.IconCredits.ShouldBe(credits);
    }

    [Fact]
    public void Copyright_ShouldShowTheCopyrightNoticeOfTheBuild()
    {
        var sut = Create();

        sut.Copyright.ShouldStartWith("Copyright ");
    }
}
