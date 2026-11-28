namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortEncryption
{
    string Encrypt(string plainText);
    string Decrypt(string cipherText);
}
