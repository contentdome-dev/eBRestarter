using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsEncryptionUtility : IOutboundPortEncryption
{
    private const string EncryptionFailedExceptionMessage = "The value could not be encrypted with Windows DPAPI. It was deliberately NOT persisted unprotected.";

    private static readonly byte[] Entropy = "eBRestarter_Secure_Entropy_2026"u8.ToArray();

    // Builds from January to April 2026 protected the key with this value. Reading it keeps such a key usable; the
    // next save protects it with the current value.
    private static readonly byte[] LegacyEntropy = "eBRestarter_Secure_Entropy_2024"u8.ToArray();

    private const string InvalidCipherTextBase64LogMessage = "The stored cipher text is not valid Base64 and could not be decrypted.";
    private const string DpapiUnprotectFailedLogMessage = "DPAPI could not unprotect the stored value; the profile was most likely copied from another machine or user.";
    private const string UnexpectedDecryptionFailureLogMessage = "Unexpected failure while decrypting a protected value.";

    private readonly ILogger<AdapterWindowsEncryptionUtility> _logger;

    public AdapterWindowsEncryptionUtility(ILogger<AdapterWindowsEncryptionUtility> logger)
    {
        _logger = logger;
    }


    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrWhiteSpace(cipherText))
        {
            return string.Empty;
        }

        ReadOnlySpan<char> cipherSpan = cipherText.AsSpan().Trim();
        if (Base64.IsValid(cipherSpan, out int decodedLength) is false)
        {
            _logger.LogApiKeyDecryptionFailed(LogLevel.Warning, null, InvalidCipherTextBase64LogMessage);

            return string.Empty;
        }

        byte[] encryptedBytes = new byte[decodedLength];
        if (Convert.TryFromBase64Chars(cipherSpan, encryptedBytes, out int bytesWritten) is false || bytesWritten != decodedLength)
        {
            _logger.LogApiKeyDecryptionFailed(LogLevel.Warning, null, InvalidCipherTextBase64LogMessage);

            return string.Empty;
        }

        try
        {
            if (TryUnprotect(encryptedBytes, Entropy, out byte[]? plainBytes, out CryptographicException? primaryFailure))
            {
                return Encoding.UTF8.GetString(plainBytes);
            }

            if (TryUnprotectLegacy(encryptedBytes, out byte[]? legacyPlainBytes))
            {
                return Encoding.UTF8.GetString(legacyPlainBytes);
            }

            _logger.LogApiKeyDecryptionFailed(LogLevel.Warning, primaryFailure, DpapiUnprotectFailedLogMessage);

            return string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogApiKeyDecryptionFailed(LogLevel.Error, exception, UnexpectedDecryptionFailureLogMessage);

            return string.Empty;
        }
    }

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
        {
            return string.Empty;
        }

        try
        {
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);

            byte[] encryptedBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);

            return Convert.ToBase64String(encryptedBytes);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(EncryptionFailedExceptionMessage, exception);
        }
    }

    private static bool TryUnprotect(
        byte[] encryptedBytes,
        byte[] entropy,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? plainBytes,
        out CryptographicException? failure)
    {
        try
        {
            plainBytes = ProtectedData.Unprotect(encryptedBytes, entropy, DataProtectionScope.CurrentUser);
            failure = null;

            return true;
        }
        catch (CryptographicException exception)
        {
            plainBytes = null;
            failure = exception;

            return false;
        }
    }

    private static bool TryUnprotectLegacy(
        byte[] encryptedBytes,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? plainBytes)
    {
        try
        {
            plainBytes = ProtectedData.Unprotect(encryptedBytes, LegacyEntropy, DataProtectionScope.CurrentUser);

            return true;
        }
        catch (CryptographicException)
        {
            plainBytes = null;

            return false;
        }
    }
}