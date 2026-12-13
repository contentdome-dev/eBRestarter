using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed class AdapterWindowsAuthenticodeVerifier : IOutboundPortExecutableSignatureVerifier
{
    private const int VerificationSucceeded = 0;


    private readonly ILogger<AdapterWindowsAuthenticodeVerifier> _logger;
    private readonly IWinTrustWrapper _winTrust;


    public AdapterWindowsAuthenticodeVerifier(ILogger<AdapterWindowsAuthenticodeVerifier> logger, IWinTrustWrapper winTrust)
    {
        _logger = logger;
        _winTrust = winTrust;
    }


    public bool IsTrustedPublisher(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        try
        {
            int verificationStatus = _winTrust.VerifyFileSignature(filePath);

            if (verificationStatus == VerificationSucceeded)
            {
                return true;
            }

            _logger.LogSignatureRejected(filePath, verificationStatus.ToString("X8"));

            return false;
        }
        catch (Exception exception)
        {
            _logger.LogVerificationError(exception, filePath);

            return false;
        }
    }
}
