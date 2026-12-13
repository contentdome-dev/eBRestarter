using System.Management;
using Microsoft.Extensions.Logging.Testing;
using Shouldly;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Infrastructure.SystemInfo.Adapters.Outbound;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.SystemInfo;

/// <summary>
/// Read-only WMI queries. The expected values are read from WMI by the test itself, so the tests do not depend on the hardware.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWmiHardwareProviderMutationTests
{
    [Fact]
    public async Task RetrieveHardwareInfoAsync_ShouldReportProcessorGraphicsCardAndMemoryFromWmi()
    {
        string expectedProcessor = QueryFirst("Win32_Processor", "Name") ?? "N/A";
        string expectedGraphicsCard = QueryFirst("Win32_VideoController", "Name") ?? "N/A";
        string expectedMemory = "N/A";
        if (long.TryParse(QueryFirst("Win32_OperatingSystem", "TotalVisibleMemorySize"), out long kilobytes))
        {
            expectedMemory = (kilobytes * 1024).ToSizeSuffix();
        }

        HardwareInfo info = await CreateSut().RetrieveHardwareInfoAsync();

        info.ShouldNotBeNull();
        info.ProcessorName.ShouldBe(expectedProcessor);
        info.GraphicsCardName.ShouldBe(expectedGraphicsCard);
        info.InstalledRam.ShouldBe(expectedMemory);
    }

    [Fact]
    public async Task RetrieveOsEditionAsync_ShouldReportTheCaptionOfTheOperatingSystem()
    {
        string expected = QueryFirst("Win32_OperatingSystem", "Caption") ?? "Windows (Unknown)";

        string edition = await CreateSut().RetrieveOsEditionAsync();

        edition.ShouldBe(expected);
    }

    private static AdapterWmiHardwareProvider CreateSut() => new(new FakeLogger<AdapterWmiHardwareProvider>());

    private static string? QueryFirst(string wmiClass, string property)
    {
        using ManagementObjectSearcher searcher = new($"SELECT {property} FROM {wmiClass}");
        using ManagementObjectCollection results = searcher.Get();

        foreach (ManagementBaseObject result in results)
        {
            using (result)
            {
                return result[property]?.ToString();
            }
        }

        return null;
    }
}
