namespace eBRestarter.Application.AutoLogon.ObjectArchetypes.DTOs;

public sealed record AutoLogonCredentials(string Username, string Domain, string Password)
{
    private static readonly string MaskedValue = new('*', 5);

    public override string ToString()
    {
        return $"{nameof(AutoLogonCredentials)} {{ {nameof(Username)} = {Username}, {nameof(Domain)} = {Domain}, {nameof(Password)} = {MaskedValue} }}";
    }
}
