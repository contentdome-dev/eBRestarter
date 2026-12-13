using FluentValidation;
using eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;

namespace eBRestarter.Infrastructure.Cleanup.BehavioralComponents.Validators;

public sealed partial class DeleteBrowserContentValidator : AbstractValidator<DeleteBrowserContentRequest>
{

    private const string BrowserTypeRequiredErrorMessage = "A valid browser type must be selected.";
    private const string DeletionOptionRequiredErrorMessage = "At least one deletion option (Cache or Cookies) must be selected.";


    public DeleteBrowserContentValidator()
    {
        RuleFor(request => request.BrowserType)
            .IsInEnum()
            .WithMessage(BrowserTypeRequiredErrorMessage);

        RuleFor(request => request)
            .Must(request => request.DeleteCache || request.DeleteCookies)
            .WithMessage(DeletionOptionRequiredErrorMessage);
    }
}
