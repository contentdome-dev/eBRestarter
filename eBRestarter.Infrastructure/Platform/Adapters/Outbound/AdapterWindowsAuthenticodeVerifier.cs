using Microsoft.Extensions.Logging;
using System;
using System.Runtime.Versioning;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed partial class AdapterWindowsAuthenticodeVerifier : IOutboundPortExecutableSignatureVerifier
{

    private const string SignatureRejectedLogMessage = "Signature verification failed for {Path} (WinVerifyTrust returned 0x{Status}). The file is unsigned, tampered with, or its certificate chain is not trusted.";
    private const string VerificationErrorLogMessage = "Unexpected error while verifying the code signature of {Path}.";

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

            LogSignatureRejected(filePath, verificationStatus.ToString("X8"));

            return false;
        }
        catch (Exception exception)
        {
            LogVerificationError(exception, filePath);

            return false;
        }
    }

    [LoggerMessage(EventId = LogEventIds.Security.SignatureVerificationRejected, Level = LogLevel.Error, Message = SignatureRejectedLogMessage)]
    private partial void LogSignatureRejected(string path, string status);

    [LoggerMessage(EventId = LogEventIds.Security.SignatureVerificationErrored, Level = LogLevel.Error, Message = VerificationErrorLogMessage)]
    private partial void LogVerificationError(Exception exception, string path);
}
