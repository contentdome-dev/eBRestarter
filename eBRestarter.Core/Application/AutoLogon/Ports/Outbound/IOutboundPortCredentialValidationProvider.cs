namespace eBRestarter.Core.Application.AutoLogon.Ports.Outbound;

public interface IOutboundPortCredentialValidationProvider
{
    bool ValidateCredentials(string username, string domain, string password);
}


