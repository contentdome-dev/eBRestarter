namespace eBRestarter.Application.Platform.Ports.Outbound;

public interface IOutboundPortExecutableSignatureVerifier
{
    bool IsTrustedPublisher(string filePath);
}
