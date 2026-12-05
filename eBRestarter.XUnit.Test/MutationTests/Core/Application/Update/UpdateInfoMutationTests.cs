using Shouldly;
using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Update;

[Trait("Category", "Mutation")]
public sealed class UpdateInfoMutationTests
{
    [Fact]
    public void Constructor_ShouldDescribeNoAvailableUpdate()
    {
        var info = new UpdateInfo();

        info.IsUpdateAvailable.ShouldBeFalse();
        info.CheckFailed.ShouldBeFalse();
        info.LatestVersion.ShouldBe(string.Empty);
        info.CurrentVersion.ShouldBe(string.Empty);
        info.DownloadUrl.ShouldBe(string.Empty);
        info.Changelog.ShouldBe(string.Empty);
    }
}
