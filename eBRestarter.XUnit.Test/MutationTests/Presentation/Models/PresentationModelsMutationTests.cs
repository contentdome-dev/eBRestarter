using Shouldly;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.DTOs;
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
        var credit = new IconCredit();

        credit.IconCreator.ShouldBeEmpty();
        credit.IconImageSource.ShouldBeEmpty();
        credit.IconHyperLink.ShouldBeEmpty();
        credit.IconHyperLinkContent.ShouldBeEmpty();
    }

    [Fact]
    public void NetworkCard_ShouldStartEmptyInBlack()
    {
        var card = new NetworkCardDisplayModel();

        card.AdapterName.ShouldBeEmpty();
        card.ReceivedData.ShouldBeEmpty();
        card.SentData.ShouldBeEmpty();
        card.ForegroundColor.ShouldBe("#000000");
    }

    [Fact]
    public void NetworkCard_ShouldBeIdentifiedByItsAdapterName()
    {
        var card = new NetworkCardDisplayModel { AdapterName = "Adapter: Ethernet" };

        card.Id.ShouldBe("Adapter: Ethernet");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoLogonDeactivate_ShouldDescribeADeactivation(bool restorePasswordlessMode)
    {
        var result = AutoLogonDialogResult.Deactivate(restorePasswordlessMode);

        result.IsDeactivateAction.ShouldBeTrue();
        result.RestorePasswordlessMode.ShouldBe(restorePasswordlessMode);
        result.Credentials.ShouldBeNull();
    }

    [Fact]
    public void AutoLogonSave_ShouldDescribeAnActivationWithTheCredentials()
    {
        var credentials = new AutoLogonCredentials("SurfUser", "WORKGROUP", "secret");

        var result = AutoLogonDialogResult.Save(credentials, disablePasswordlessMode: true);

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
