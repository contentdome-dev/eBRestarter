namespace eBRestarter.Application.Platform.Ports.Outbound;

public interface IOutboundPortApplicationLifetime
{
    void ExitApplication(int exitCode);
}
