using System;
using FluentValidation;
using eBRestarter.Core.Application.Common.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Common.Ports.Outbound;

namespace eBRestarter.Infrastructure.Common.Adapters.Outbound;

public sealed class AdapterFluentValidationWrapper<T>(
    IValidator<T> validator)
    : IOutboundPortApplicationValidator<T>
{

    private readonly IValidator<T> _validator = validator;


    public ValidationResult Validate(T request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var fluentValidationResult = _validator.Validate(request);

        if (fluentValidationResult.IsValid)
        {
            return ValidationResult.Success();
        }

        var validationErrors = fluentValidationResult.Errors.ConvertAll(validationFailure => new ValidationError(validationFailure.ErrorMessage));

        return new ValidationResult(false, validationErrors);
    }
}

