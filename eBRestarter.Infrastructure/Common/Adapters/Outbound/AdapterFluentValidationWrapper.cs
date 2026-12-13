using System;
using FluentValidation;
using eBRestarter.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Application.Common.Ports.Outbound;

namespace eBRestarter.Infrastructure.Common.Adapters.Outbound;

public sealed class AdapterFluentValidationWrapper<T>
    : IOutboundPortApplicationValidator<T>
{
    private readonly IValidator<T> _validator;

    public AdapterFluentValidationWrapper(IValidator<T> validator)
    {
        _validator = validator;
    }


    public ValidationResult Validate(T request)
    {
        ArgumentNullException.ThrowIfNull(request);

        FluentValidation.Results.ValidationResult fluentValidationResult = _validator.Validate(request);

        if (fluentValidationResult.IsValid)
        {
            return ValidationResult.Success();
        }

        List<ValidationError> validationErrors = fluentValidationResult.Errors.ConvertAll(validationFailure => new ValidationError(validationFailure.ErrorMessage));

        return new ValidationResult(false, validationErrors);
    }
}

