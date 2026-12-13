namespace eBRestarter.Application.Api.ObjectArchetypes.DTOs;

public sealed record ApiCredentials(string Username, string ApiKey)
{
    // Keeps the API key out of ToString() output (logs, debugger displays).
    public override string ToString()
    {
        return $"{nameof(ApiCredentials)} {{ Username = {Username} }}";
    }
}
