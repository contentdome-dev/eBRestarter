namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortExecutableSignatureVerifier
{
    bool IsTrustedPublisher(string filePath);
}
