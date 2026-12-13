using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Outbound;
using eBRestarter.Infrastructure.SystemInfo.BehavioralComponents.Extensions;
using Microsoft.Extensions.Logging;
using System.Management;
using System.Runtime.Versioning;

namespace eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed class AdapterWmiHardwareProvider : IOutboundPortHardwareInfoProvider, IOutboundPortOsEditionProvider
{
    private const long BytesPerKilobyte = 1024;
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


    public Task<HardwareInfo> RetrieveHardwareInfoAsync()
    {
        return Task.Run(RetrieveHardwareInfo);
    }

    public Task<string> RetrieveOsEditionAsync()
    {
        return Task.Run(RetrieveOsEdition);
    }

    private HardwareInfo RetrieveHardwareInfo()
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
    }

    private string RetrieveOsEdition()
    {
        return RetrieveWmiValue(WmiClassOperatingSystem, WmiPropertyCaption) ?? UnknownOsEditionFallbackText;
    }

    private string? RetrieveWmiValue(string wmiClass, string property)
    {
        try
        {
            using ManagementObjectSearcher searcher = new($"SELECT {property} FROM {wmiClass}");
            using ManagementObjectCollection collection = searcher.Get();

            using ManagementObjectCollection.ManagementObjectEnumerator enumerator = collection.GetEnumerator();

            if (enumerator.MoveNext() is false)
            {
                return null;
            }

            using ManagementBaseObject managementObject = enumerator.Current;

            return managementObject[property]?.ToString();
        }
        catch (Exception exception)
        {
            _logger.LogErrorRetrievingWmiData(exception, wmiClass, property);
        }

        return null;
    }
}
