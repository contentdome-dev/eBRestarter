using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;
using eBRestarter.Presentation.ObjectArchetypes.Models.DisplayModels;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Models;

[Trait("Category", "Mutation")]
public sealed class PresentationModelsMutationTests
{
    [Fact]
    public void IconCredit_ShouldStartEmpty()
    {
        IconCredit credit = new();

        credit.IconCreator.ShouldBeEmpty();
        credit.IconImageSource.ShouldBeEmpty();
        credit.IconHyperLink.ShouldBeEmpty();
        credit.IconHyperLinkContent.ShouldBeEmpty();
    }

    [Fact]
    public void NetworkCard_ShouldStartEmptyInBlack()
    {
        NetworkCardDisplayModel card = new();

        card.AdapterName.ShouldBeEmpty();
        card.ReceivedData.ShouldBeEmpty();
        card.SentData.ShouldBeEmpty();
        card.ForegroundColor.ShouldBe("#000000");
    }

    [Fact]
    public void NetworkCard_ShouldBeIdentifiedByItsAdapterName()
    {
        NetworkCardDisplayModel card = new() { AdapterName = "Adapter: Ethernet" };

        card.Id.ShouldBe("Adapter: Ethernet");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoLogonDeactivate_ShouldDescribeADeactivation(bool restorePasswordlessMode)
    {
        AutoLogonDialogResult result = AutoLogonDialogResult.Deactivate(restorePasswordlessMode);

        result.IsDeactivateAction.ShouldBeTrue();
        result.RestorePasswordlessMode.ShouldBe(restorePasswordlessMode);
        result.Credentials.ShouldBeNull();
    }

    [Fact]
    public void AutoLogonSave_ShouldDescribeAnActivationWithTheCredentials()
    {
        AutoLogonCredentials credentials = new("SurfUser", "WORKGROUP", "secret");

        AutoLogonDialogResult result = AutoLogonDialogResult.Save(credentials, disablePasswordlessMode: true);

        result.IsDeactivateAction.ShouldBeFalse();
        result.Credentials.ShouldBe(credentials);
        result.DisablePasswordlessMode.ShouldBeTrue();
    }

    [Fact]
    public void AutoLogonCancel_ShouldReturnNoResult()
    {
        AutoLogonDialogResult.Cancel().ShouldBeNull();
    }
}
