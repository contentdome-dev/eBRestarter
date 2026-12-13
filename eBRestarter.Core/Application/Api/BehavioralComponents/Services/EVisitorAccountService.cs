using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Api.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Api.BehavioralComponents.Services;

public sealed class EVisitorAccountService : IInboundPortEVisitorAccountService
{
    private readonly IOutboundPortApiAuthenticationProvider _authenticationProvider;
    private readonly IOutboundPortEVisitorApiProvider _api;
    private readonly IInboundPortSettingsStore _settingsStore;

    public EVisitorAccountService(
        IOutboundPortApiAuthenticationProvider authenticationProvider,
        IOutboundPortEVisitorApiProvider api,
        IInboundPortSettingsStore settingsStore)
    {
        _authenticationProvider = authenticationProvider;
        _api = api;
        _settingsStore = settingsStore;
    }

    public ApiCredentials? Credentials
    {
        get
        {
            GeneralSettings settings = _settingsStore.Current.Settings;

            if (settings.HasApiCredentials is false)
            {
                return null;
            }

            return new ApiCredentials(settings.ApiUsername, settings.ApiKey);
        }
    }

    public async Task<ApiCredentialsCheck> ActivateAsync(string username, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        ApiCredentialsCheck check = await _authenticationProvider.VerifyCredentialsAsync(username, apiKey).ConfigureAwait(false);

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

    public Task<EarningsData?> RetrieveEarningsAsync()
    {
        ApiCredentials? credentials = Credentials;

        if (credentials is null)
        {
            return Task.FromResult<EarningsData?>(null);
        }

        return _api.RetrieveEarningsAsync(credentials);
    }

    public Task<IpInfoData?> RetrieveIpInfoAsync()
    {
        return _api.RetrieveIpInfoAsync();
    }
}
