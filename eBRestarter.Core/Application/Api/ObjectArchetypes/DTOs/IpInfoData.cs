namespace eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;

public sealed record IpInfoData(
    string IpAddress,
    string Hostname,
    string CountryCode,
    string CountryName
);
