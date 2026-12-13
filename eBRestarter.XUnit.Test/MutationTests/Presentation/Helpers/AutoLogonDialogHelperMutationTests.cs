using NSubstitute;
using Shouldly;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class AutoLogonDialogHelperMutationTests
{
    private static readonly AutoLogonCredentials Credentials = new("alice", "WORKGROUP", "secret");

    private readonly IAutoLogonDialogInput _input = Substitute.For<IAutoLogonDialogInput>();

    [Fact]
    public void CreateLayout_ShouldOfferToRestoreWindowsHello_WhenAnAdministratorHasItSwitchedOff()
    {
        AutoLogonDialogHelper.CreateLayout("alice", "WORKGROUP", isPasswordlessEnabled: false, isAdmin: true).ShouldBe(
            new AutoLogonDialogLayout("alice", "WORKGROUP", OfferRestorePasswordless: true, ShowAdminWarning: false, CanSave: true, OfferDisablePasswordless: false));
    }

    [Fact]
    public void CreateLayout_ShouldOnlyAskForTheCredentials_WhenAUserHasWindowsHelloSwitchedOff()
    {
        AutoLogonDialogHelper.CreateLayout("alice", "WORKGROUP", isPasswordlessEnabled: false, isAdmin: false).ShouldBe(
            new AutoLogonDialogLayout("alice", "WORKGROUP", OfferRestorePasswordless: false, ShowAdminWarning: false, CanSave: true, OfferDisablePasswordless: false));
    }

    [Fact]
    public void CreateLayout_ShouldWarnAndBlockSaving_WhenWindowsHelloIsRequiredAndTheUserIsNoAdministrator()
    {
        AutoLogonDialogHelper.CreateLayout("alice", "WORKGROUP", isPasswordlessEnabled: true, isAdmin: false).ShouldBe(
            new AutoLogonDialogLayout("alice", "WORKGROUP", OfferRestorePasswordless: false, ShowAdminWarning: true, CanSave: false, OfferDisablePasswordless: false));
    }

    [Fact]
    public void CreateLayout_ShouldOfferToSwitchOffWindowsHello_WhenItIsRequiredAndTheUserIsAnAdministrator()
    {
        AutoLogonDialogHelper.CreateLayout("alice", "WORKGROUP", isPasswordlessEnabled: true, isAdmin: true).ShouldBe(
            new AutoLogonDialogLayout("alice", "WORKGROUP", OfferRestorePasswordless: false, ShowAdminWarning: false, CanSave: true, OfferDisablePasswordless: true));
    }

    [Fact]
    public void CreateLayout_ShouldLeaveTheFieldsEmpty_WhenNoUserOrDomainIsKnown()
    {
        AutoLogonDialogLayout layout = AutoLogonDialogHelper.CreateLayout(null, null, isPasswordlessEnabled: false, isAdmin: false);

        layout.Username.ShouldBeEmpty();
        layout.Domain.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CreateResult_ShouldSaveTheCredentials_WhenTheUserChoseSave(bool disablePasswordless)
    {
        _input.GetCredentials().Returns(Credentials);
        _input.DisablePasswordlessMode.Returns(disablePasswordless);

        AutoLogonDialogResult? result = AutoLogonDialogHelper.CreateResult(DialogChoice.Primary, _input);

        result.ShouldNotBeNull();
        result.IsDeactivateAction.ShouldBeFalse();
        result.Credentials.ShouldBe(Credentials);
        result.DisablePasswordlessMode.ShouldBe(disablePasswordless);
        result.RestorePasswordlessMode.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CreateResult_ShouldDeactivateWithoutReadingTheCredentials_WhenTheUserChoseDeactivate(bool restorePasswordless)
    {
        _input.RestorePasswordlessMode.Returns(restorePasswordless);

        AutoLogonDialogResult? result = AutoLogonDialogHelper.CreateResult(DialogChoice.Secondary, _input);

        result.ShouldNotBeNull();
        result.IsDeactivateAction.ShouldBeTrue();
        result.RestorePasswordlessMode.ShouldBe(restorePasswordless);
        result.Credentials.ShouldBeNull();
        _input.DidNotReceive().GetCredentials();
    }

    [Fact]
    public void CreateResult_ShouldCancelWithoutReadingTheInput_WhenTheDialogWasClosed()
    {
        AutoLogonDialogHelper.CreateResult(DialogChoice.None, _input).ShouldBeNull();

        _input.DidNotReceive().GetCredentials();
        _ = _input.DidNotReceive().DisablePasswordlessMode;
        _ = _input.DidNotReceive().RestorePasswordlessMode;
    }
}
