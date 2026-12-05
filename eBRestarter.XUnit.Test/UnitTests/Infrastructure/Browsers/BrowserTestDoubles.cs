using NSubstitute;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;

namespace eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;

/// <summary>
/// Substitutes shared by the browser tests. Paths are joined with a backslash, the dedicated profiles
/// live below <see cref="ProfilesRoot"/>.
/// </summary>
internal sealed class BrowserTestDoubles
{
    public const string ProfilesRoot = @"C:\App\BrowserProfiles";

    public BrowserTestDoubles()
    {
        StoragePaths.RetrieveBrowserProfilesPath().Returns(ProfilesRoot);
        FileSystem.CombinePaths(Arg.Any<string[]>()).Returns(call => string.Join(@"\", call.Arg<string[]>()));
        ProcessService.FindProfileProcesses(Arg.Any<string>(), Arg.Any<string>()).Returns(new List<int>());
        ProcessControl.OpenUrlInBrowser(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
    }

    public IOutboundPortOsProcessControl ProcessControl { get; } = Substitute.For<IOutboundPortOsProcessControl>();

    public IOutboundPortSystemConfigurationRepository Registry { get; } = Substitute.For<IOutboundPortSystemConfigurationRepository>();

    public IOutboundPortFileSystem FileSystem { get; } = Substitute.For<IOutboundPortFileSystem>();

    public IBrowserProcessService ProcessService { get; } = Substitute.For<IBrowserProcessService>();

    public IOutboundPortOsAppPathProvider StoragePaths { get; } = Substitute.For<IOutboundPortOsAppPathProvider>();

    public static string ProfileOf(BrowserType type) => $@"{ProfilesRoot}\{type}";
}
