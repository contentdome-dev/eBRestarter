using Microsoft.Extensions.Logging;
using System;
using System.Management;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed partial class AdapterWmiHardwareProvider : IOutboundPortHardwareInfoProvider, IOutboundPortOsEditionProvider
{
    private const long BytesPerKilobyte = 1024;
    private const string ErrorRetrievingWmiDataLogMessage = "Error retrieving WMI data: {Class}.{Property}";
    private const string NotAvailableFallbackText = "N/A";
    private const string UnknownOsEditionFallbackText = "Windows (Unknown)";
    private const string WmiClassOperatingSystem = "Win32_OperatingSystem";
    private const string WmiClassProcessor = "Win32_Processor";
    private const string WmiClassVideoController = "Win32_VideoController";
    private const string WmiPropertyCaption = "Caption";
    private const string WmiPropertyName = "Name";
    private const string WmiPropertyTotalVisibleMemorySize = "TotalVisibleMemorySize";

    private readonly ILogger<AdapterWmiHardwareProvider> _logger;


    public AdapterWmiHardwareProvider(ILogger<AdapterWmiHardwareProvider> logger)
    {
        _logger = logger;
    }


    public async Task<HardwareInfo> RetrieveHardwareInfoAsync()
    {
        return await Task.Run(() =>
        {
            string cpu = RetrieveWmiValue(WmiClassProcessor, WmiPropertyName) ?? NotAvailableFallbackText;
            string gpu = RetrieveWmiValue(WmiClassVideoController, WmiPropertyName) ?? NotAvailableFallbackText;
            string? ramRaw = RetrieveWmiValue(WmiClassOperatingSystem, WmiPropertyTotalVisibleMemorySize);

            string ramFormatted = NotAvailableFallbackText;

            if (long.TryParse(ramRaw, out long ramKb))
            {
                ramFormatted = (ramKb * BytesPerKilobyte).ToSizeSuffix();
            }

            return new HardwareInfo
            {
                ProcessorName = cpu,
                GraphicsCardName = gpu,
                InstalledRam = ramFormatted
            };
        }).ConfigureAwait(false);
    }

    public async Task<string> RetrieveOsEditionAsync()
    {
        return await Task.Run(() => RetrieveWmiValue(WmiClassOperatingSystem, WmiPropertyCaption) ?? UnknownOsEditionFallbackText).ConfigureAwait(false);
    }

    private string? RetrieveWmiValue(string wmiClass, string property)
    {
        try
        {
            using ManagementObjectSearcher searcher = new($"SELECT {property} FROM {wmiClass}");
            using ManagementObjectCollection collection = searcher.Get();

            using ManagementObjectCollection.ManagementObjectEnumerator enumerator = collection.GetEnumerator();

            if (!enumerator.MoveNext())
            {
                return null;
            }

            using ManagementBaseObject managementObject = enumerator.Current;

            return managementObject[property]?.ToString();
        }
        catch (Exception exception)
        {
            LogErrorRetrievingWmiData(exception, wmiClass, property);
        }

        return null;
    }

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.WmiQueryFailed, Level = LogLevel.Error, Message = ErrorRetrievingWmiDataLogMessage)]
    private partial void LogErrorRetrievingWmiData(Exception exception, string @class, string property);
}
