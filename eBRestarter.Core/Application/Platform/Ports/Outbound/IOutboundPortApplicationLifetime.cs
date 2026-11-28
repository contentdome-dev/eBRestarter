namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortApplicationLifetime
{
    void ExitApplication(int exitCode);
}
