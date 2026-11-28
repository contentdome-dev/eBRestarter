namespace eBRestarter.Core.Application.AutoLogon.Ports.Outbound;

public interface IOutboundPortOsAutoLogonRepository
{
    void EnableAutoLogon(string username, string domain, string password);
    bool IsPasswordlessAuthEnabled();
    void SetPasswordlessAuth(bool enable);
    void DisableAutoLogon();
    bool IsAutoLogonEnabled();
}
