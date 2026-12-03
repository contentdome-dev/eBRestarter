using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Browsers;

[Trait("Category", "Mutation")]
public sealed class BrowserInfoMutationTests
{
    [Fact]
    public void Constructor_ShouldInitializeAllTextsAsEmpty()
    {
        var info = new BrowserInfo();

        info.Name.ShouldBe(string.Empty);
        info.Version.ShouldBe(string.Empty);
        info.IconPath.ShouldBe(string.Empty);
        info.DownloadUrl.ShouldBe(string.Empty);
        info.IsInstalled.ShouldBeFalse();
    }
}
