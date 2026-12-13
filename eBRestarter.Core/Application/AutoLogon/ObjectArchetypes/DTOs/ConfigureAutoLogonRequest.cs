namespace eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

public sealed record ConfigureAutoLogonRequest(
    bool IsDeactivateAction,
    bool DisablePasswordlessMode = false,
    bool RestorePasswordlessMode = false,
    string? Username = null,
    string? Domain = null,
    string? Password = null
)
{
    private static readonly string MaskedValue = new('*', 5);

    public override string ToString()
    {
        return $"{nameof(ConfigureAutoLogonRequest)} {{ {nameof(IsDeactivateAction)} = {IsDeactivateAction}, "
               + $"{nameof(DisablePasswordlessMode)} = {DisablePasswordlessMode}, "
               + $"{nameof(RestorePasswordlessMode)} = {RestorePasswordlessMode}, "
               + $"{nameof(Username)} = {Username}, {nameof(Domain)} = {Domain}, {nameof(Password)} = {MaskedValue} }}";
    }
}
