using Microsoft.Extensions.Logging;
using NSubstitute;
using eBRestarter.Infrastructure.Common.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Common;

[Trait("Category", "Mutation")]
public sealed class AdapterMicrosoftExtensionsLoggerWrapperMutationTests
{
    [Fact]
    public void BeginScope_ShouldOpenAScopeWithTheGivenKeyAndValue()
    {
        var logger = Substitute.For<ILogger<AdapterMicrosoftExtensionsLoggerWrapperMutationTests>>();
        var sut = new AdapterMicrosoftExtensionsLoggerWrapper<AdapterMicrosoftExtensionsLoggerWrapperMutationTests>(logger);

        sut.BeginScope("RunId", 42);

        logger.Received(1).BeginScope(Arg.Is<Dictionary<string, object?>>(scope => scope.Count == 1 && Equals(scope["RunId"], 42)));
    }
}
