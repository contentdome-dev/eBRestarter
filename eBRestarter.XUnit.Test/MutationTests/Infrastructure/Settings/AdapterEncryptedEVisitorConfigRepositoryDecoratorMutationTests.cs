using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;
using eBRestarter.Infrastructure.Settings.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Settings;

[Trait("Category", "Mutation")]
public sealed class AdapterEncryptedEVisitorConfigRepositoryDecoratorMutationTests
{
    private readonly IOutboundPortEncryption _encryption = Substitute.For<IOutboundPortEncryption>();
    private readonly IOutboundPortEVisitorConfigRepository _inner = Substitute.For<IOutboundPortEVisitorConfigRepository>();

    [Fact]
    public void LoadConfig_ShouldNotDecrypt_WhenNoKeyIsStored()
    {
        var stored = new AppConfig { Username = "SurfUser" };
        _inner.LoadConfig().Returns(stored);

        var config = CreateSut().LoadConfig();

        config.ShouldBe(stored);
        _encryption.DidNotReceiveWithAnyArgs().Decrypt(default!);
    }

    [Fact]
    public void SaveConfig_ShouldThrowArgumentNullException_WhenTheConfigIsNull()
    {
        Should.Throw<ArgumentNullException>(() => CreateSut().SaveConfig(null!));
        _inner.DidNotReceiveWithAnyArgs().SaveConfig(default!);
    }

    private AdapterEncryptedEVisitorConfigRepositoryDecorator CreateSut() =>
        new(_inner, _encryption, NullLogger<AdapterEncryptedEVisitorConfigRepositoryDecorator>.Instance);
}
