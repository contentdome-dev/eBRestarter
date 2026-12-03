using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Cleanup;

[Trait("Category", "Mutation")]
public sealed class DeleteBrowserContentValidatorMutationTests
{
    private readonly DeleteBrowserContentValidator _sut = new();

    [Fact]
    public void Validate_ShouldRejectAnUnknownBrowserType()
    {
        var result = _sut.Validate(new DeleteBrowserContentRequest((BrowserType)99, DeleteCookies: true, DeleteCache: true, ForceCloseProcess: false));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("A valid browser type must be selected.");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Validate_ShouldAcceptASingleDeletionOption(bool deleteCookies, bool deleteCache)
    {
        _sut.Validate(new DeleteBrowserContentRequest(BrowserType.Edge, deleteCookies, deleteCache, ForceCloseProcess: false)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_ShouldRequireADeletionOption()
    {
        var result = _sut.Validate(new DeleteBrowserContentRequest(BrowserType.Edge, DeleteCookies: false, DeleteCache: false, ForceCloseProcess: true));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("At least one deletion option (Cache or Cookies) must be selected.");
    }
}
