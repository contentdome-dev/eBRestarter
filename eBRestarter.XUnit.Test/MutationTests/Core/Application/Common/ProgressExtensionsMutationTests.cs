using Shouldly;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Common;

[Trait("Category", "Mutation")]
public sealed class ProgressExtensionsMutationTests
{
    [Fact]
    public void Convert_ShouldPassEveryReportOnRightAway_InItsOrder()
    {
        var received = new List<int>();
        var progress = new SynchronousProgress<int>(received.Add).Convert<int, int>(value => value * 10);

        progress.Report(1);
        progress.Report(2);

        received.ShouldBe([10, 20]);
    }

    [Fact]
    public void Convert_ShouldThrowArgumentNullException_WhenTheTargetIsMissing()
    {
        IProgress<int> target = null!;

        Should.Throw<ArgumentNullException>(() => target.Convert<int, int>(value => value));
    }

    [Fact]
    public void Convert_ShouldThrowArgumentNullException_WhenTheConversionIsMissing()
    {
        var target = new SynchronousProgress<int>(_ => { });

        Should.Throw<ArgumentNullException>(() => target.Convert<int, int>(null!));
    }
}
