using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Infrastructure.Settings.Adapters.Outbound;

/// <summary>
/// Decorator that keeps the API key encrypted on disk while the rest of the application only sees plain text.
/// </summary>
public sealed class AdapterEncryptedEVisitorConfigRepositoryDecorator : IOutboundPortEVisitorConfigRepository
{
    private const string SaveAbortedExceptionMessage = "The configuration was not saved because the API key could not be encrypted.";

    private readonly IOutboundPortEncryption _encryption;
    private readonly IOutboundPortEVisitorConfigRepository _inner;
    private readonly ILogger<AdapterEncryptedEVisitorConfigRepositoryDecorator> _logger;

    // A stored key that could not be decrypted (another Windows user, a copied profile). It is written back unchanged
    // until the credentials are replaced or removed, so that saving an unrelated setting does not destroy it.
    private string? _undecryptableKey;

    public AdapterEncryptedEVisitorConfigRepositoryDecorator(
        IOutboundPortEVisitorConfigRepository inner,
        IOutboundPortEncryption encryption,
        ILogger<AdapterEncryptedEVisitorConfigRepositoryDecorator> logger)
    {
        _inner = inner;
        _encryption = encryption;
        _logger = logger;
    }

    public AppConfig LoadConfig()
    {
        AppConfig config = _inner.LoadConfig();

        _undecryptableKey = null;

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
                _logger.LogKeyNotDecryptable();
            }
        }
        catch (Exception exception)
        {
            _logger.LogDecryptionFailed(exception);

            plainKey = string.Empty;
        }

        if (string.IsNullOrEmpty(plainKey))
        {
            _undecryptableKey = config.Settings.ApiKey;
        }

        return WithApiKey(config, plainKey);
    }

    public void SaveConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrEmpty(config.Settings.ApiKey))
        {
            // Without a user name the credentials were removed; otherwise the key only could not be read.
            if (_undecryptableKey is not null && string.IsNullOrEmpty(config.Settings.ApiUsername) is false)
            {
                _inner.SaveConfig(WithApiKey(config, _undecryptableKey));

                return;
            }

            _inner.SaveConfig(config);

            _undecryptableKey = null;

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

        _inner.SaveConfig(WithApiKey(config, cipherText));
        _undecryptableKey = null;
    }

    private static AppConfig WithApiKey(AppConfig config, string apiKey)
    {
        GeneralSettings updatedSettings = config.Settings with
        {
            ApiKey = apiKey
        };

        return config with
        {
            Settings = updatedSettings
        };
    }
}
