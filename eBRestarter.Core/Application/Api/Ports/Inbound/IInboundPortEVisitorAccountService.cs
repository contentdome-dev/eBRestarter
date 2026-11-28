using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Api.Ports.Inbound;

/// <summary>
/// The user's eBesucher API access: credentials and the statistics that require them.
/// </summary>
public interface IInboundPortEVisitorAccountService
{
    /// <summary>The stored credentials, or <see langword="null"/> when the API is not activated.</summary>
    ApiCredentials? Credentials { get; }

    /// <summary>
    /// Checks the credentials against the eBesucher API and stores them when they are valid.
    /// </summary>
    /// <exception cref="InvalidOperationException">The credentials could not be stored.</exception>
    Task<ApiCredentialsCheck> ActivateAsync(string username, string apiKey);

    void RemoveCredentials();

    /// <summary>
    /// Reads the credentials file written by older eBRestarter versions (username and key as binary strings).
    /// </summary>
    /// <exception cref="IOException">The file could not be read or has an unexpected format.</exception>
    ApiCredentials ReadLegacyCredentialsFile(string filePath);

    /// <summary>Earnings statistics; <see langword="null"/> when the API is not activated or the request failed.</summary>
    Task<EarningsData?> RetrieveEarningsAsync();

    Task<IpInfoData?> RetrieveIpInfoAsync();
}
