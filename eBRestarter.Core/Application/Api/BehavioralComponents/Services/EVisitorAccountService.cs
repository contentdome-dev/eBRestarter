using System.Text;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Core.Application.Api.Ports.Outbound;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Api.BehavioralComponents.Services;

public sealed class EVisitorAccountService(
    IOutboundPortApiAuthenticationProvider authenticationProvider,
    IOutboundPortEVisitorApiProvider api,
    IOutboundPortFileSystem fileSystem,
    IInboundPortSettingsStore settingsStore) : IInboundPortEVisitorAccountService
{
    private readonly IOutboundPortFileSystem _fileSystem = fileSystem;
    private readonly IOutboundPortApiAuthenticationProvider _authenticationProvider = authenticationProvider;
    private readonly IOutboundPortEVisitorApiProvider _api = api;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;

    public ApiCredentials? Credentials
    {
        get
        {
            var settings = _settingsStore.Current.Settings;
            return settings.HasApiCredentials ? new ApiCredentials(settings.ApiUsername, settings.ApiKey) : null;
        }
    }

    public async Task<ApiCredentialsCheck> ActivateAsync(string username, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        var check = await _authenticationProvider.VerifyCredentialsAsync(username, apiKey).ConfigureAwait(false);

        if (check == ApiCredentialsCheck.Valid)
        {
            _settingsStore.Update(config => config with { Settings = config.Settings.WithApiCredentials(username, apiKey) });
        }

        return check;
    }

    public void RemoveCredentials()
    {
        _settingsStore.Update(config => config with { Settings = config.Settings.WithoutApiCredentials() });
    }

    public ApiCredentials ReadLegacyCredentialsFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        try
        {
            using var stream = _fileSystem.OpenRead(filePath);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            return new ApiCredentials(reader.ReadString(), reader.ReadString());
        }
        catch (Exception exception) when (exception is EndOfStreamException or FormatException)
        {
            // A broken length prefix makes ReadString throw FormatException; the port promises IOException for a bad file.
            throw new IOException("The credentials file has an unexpected format.", exception);
        }
    }

    public Task<EarningsData?> RetrieveEarningsAsync()
    {
        var credentials = Credentials;
        return credentials is null ? Task.FromResult<EarningsData?>(null) : _api.RetrieveEarningsAsync(credentials);
    }

    public Task<IpInfoData?> RetrieveIpInfoAsync() => _api.RetrieveIpInfoAsync();
}
