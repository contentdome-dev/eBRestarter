namespace eBRestarter.Application.Common.ObjectArchetypes.DTOs;

public sealed record ValidationResult(bool IsValid, IReadOnlyList<ValidationError> Errors)
{
    public static ValidationResult Success()
    {
        return new(true, []);
    }

    public static ValidationResult Fail(string errorMessage)
    {
        return new(false, [new ValidationError(errorMessage)]);
    }

    public static ValidationResult Fail(IEnumerable<string> errorMessages)
    {
        List<ValidationError> errors = errorMessages.Select(message => new ValidationError(message)).ToList();

        return new ValidationResult(false, errors);
    }
}
