using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;
using eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Common;

[Trait("Category", "Mutation")]
public sealed class AdapterFluentValidationWrapperMutationTests
{
    private readonly AdapterFluentValidationWrapper<DeleteBrowserContentRequest> _sut = new(new DeleteBrowserContentValidator());

    [Fact]
    public void Validate_ShouldThrowArgumentNullException_WhenTheRequestIsNull()
    {
        Should.Throw<ArgumentNullException>(() => _sut.Validate(null!));
    }

    [Fact]
    public void Validate_ShouldPassEveryErrorMessageOn()
    {
        ValidationResult result = _sut.Validate(new DeleteBrowserContentRequest((BrowserType)99, DeleteCookies: false, DeleteCache: false, ForceCloseProcess: false));

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(error => error.ErrorMessage).ShouldBe(
            new[] { "A valid browser type must be selected.", "At least one deletion option (Cache or Cookies) must be selected." });
    }

    [Fact]
    public void Validate_ShouldSucceedWithoutErrors_WhenTheRequestIsValid()
    {
        ValidationResult result = _sut.Validate(new DeleteBrowserContentRequest(BrowserType.Chrome, DeleteCookies: true, DeleteCache: false, ForceCloseProcess: false));

        result.IsValid.ShouldBeTrue();
        result.Errors.ShouldBeEmpty();
    }
}
