using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Infrastructure.Settings.Adapters.Outbound;

/// <summary>
/// Decorator that keeps the API key encrypted on disk while the rest of the application only sees plain text.
/// </summary>
public sealed partial class AdapterEncryptedEVisitorConfigRepositoryDecorator(
    IOutboundPortEVisitorConfigRepository inner,
    IOutboundPortEncryption encryption,
    ILogger<AdapterEncryptedEVisitorConfigRepositoryDecorator> logger)
    : IOutboundPortEVisitorConfigRepository
{
    private const string SaveAbortedExceptionMessage = "The configuration was not saved because the API key could not be encrypted.";

    private readonly IOutboundPortEncryption _encryption = encryption;
    private readonly IOutboundPortEVisitorConfigRepository _inner = inner;
    private readonly ILogger<AdapterEncryptedEVisitorConfigRepositoryDecorator> _logger = logger;

    public AppConfig LoadConfig()
    {
        var config = _inner.LoadConfig();

        if (string.IsNullOrEmpty(config.Settings.ApiKey))
        {
            return config;
        }

        string plainKey;

        try
        {
            plainKey = _encryption.Decrypt(config.Settings.ApiKey);

            if (string.IsNullOrEmpty(plainKey))
            {
                LogKeyNotDecryptable();
            }
        }
        catch (Exception exception)
        {
            LogDecryptionFailed(exception);
            plainKey = string.Empty;
        }

        return config with { Settings = config.Settings with { ApiKey = plainKey } };
    }

    public void SaveConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrEmpty(config.Settings.ApiKey))
        {
            _inner.SaveConfig(config);
            return;
        }

        string cipherText;

        try
        {
            cipherText = _encryption.Encrypt(config.Settings.ApiKey);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(SaveAbortedExceptionMessage, exception);
        }

        if (string.IsNullOrEmpty(cipherText))
        {
            throw new InvalidOperationException(SaveAbortedExceptionMessage);
        }

        _inner.SaveConfig(config with { Settings = config.Settings with { ApiKey = cipherText } });
    }

    [LoggerMessage(EventId = LogEventIds.Configuration.ApiKeyNotDecryptable, Level = LogLevel.Warning,
        Message = "The API key could not be decrypted (possibly a different machine or user). It must be entered again.")]
    private partial void LogKeyNotDecryptable();

    [LoggerMessage(EventId = LogEventIds.Configuration.ApiKeyDecryptionFailed, Level = LogLevel.Error,
        Message = "Error while decrypting the API key.")]
    private partial void LogDecryptionFailed(Exception exception);
}
