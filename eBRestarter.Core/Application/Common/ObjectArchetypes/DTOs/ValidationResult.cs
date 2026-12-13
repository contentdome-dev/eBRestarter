namespace eBRestarter.Application.Common.ObjectArchetypes.DTOs;

public sealed record ValidationResult(bool IsValid, IReadOnlyList<ValidationError> Errors)
{
    public static ValidationResult Success() => new(true, []);

    public static ValidationResult Fail(string errorMessage) => new(false, [new ValidationError(errorMessage)]);

    public static ValidationResult Fail(IEnumerable<string> errorMessages)
    {
        ValidationError[] errors = [.. errorMessages.Select(message => new ValidationError(message))];

        return new ValidationResult(false, errors);
    }
}
