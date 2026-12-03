using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Settings;

/// <summary>
/// The repository is a substitute that always returns the same configuration, like an unchanged settings file.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class SettingsStoreServiceMutationTests
{
    private readonly IOutboundPortEVisitorConfigRepository _repository = Substitute.For<IOutboundPortEVisitorConfigRepository>();
    private readonly List<AppConfig> _changes = [];
    private readonly SettingsStoreService _sut;

    public SettingsStoreServiceMutationTests()
    {
        _repository.LoadConfig().Returns(_ => new AppConfig { Username = "Stored" });
        _sut = new SettingsStoreService(_repository);
        _sut.Changed += (_, config) => _changes.Add(config);
    }

    [Fact]
    public void Current_ShouldLoadTheSettingsOnlyOnce()
    {
        var first = _sut.Current;
        var second = _sut.Current;

        second.ShouldBeSameAs(first);
        _repository.Received(1).LoadConfig();
    }

    [Fact]
    public void Update_ShouldBuildOnTheLatestChangeInsteadOfReloading()
    {
        _sut.Current.Username.ShouldBe("Stored");

        _sut.Update(config => config with { Username = "First" });
        var updated = _sut.Update(config => config with { Settings = config.Settings with { Language = 1 } });

        updated.Username.ShouldBe("First");
        updated.Settings.Language.ShouldBe(1);
        _sut.Current.ShouldBe(updated);
        _repository.Received(1).LoadConfig();
    }

    [Fact]
    public void Update_ShouldNeitherSaveNorNotify_WhenNothingChanged()
    {
        var current = _sut.Current;

        var result = _sut.Update(config => config with { });

        result.ShouldBeSameAs(current);
        _repository.DidNotReceiveWithAnyArgs().SaveConfig(default!);
        _changes.ShouldBeEmpty();
    }

    [Fact]
    public void Update_ShouldSaveAndNotify_WhenSomethingChanged()
    {
        var updated = _sut.Update(config => config with { Username = "Changed" });

        _repository.Received(1).SaveConfig(updated);
        _changes.ShouldHaveSingleItem().ShouldBeSameAs(updated);
    }

    [Fact]
    public void Update_ShouldThrowWithoutSaving_WhenTheChangeIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => _sut.Update(null!));

        _repository.DidNotReceiveWithAnyArgs().SaveConfig(default!);
    }

    [Fact]
    public void Update_ShouldExplainTheProblem_WhenTheChangeReturnsNoConfiguration()
    {
        var exception = Should.Throw<InvalidOperationException>(() => _sut.Update(_ => null!));

        exception.Message.ShouldNotBeNullOrWhiteSpace();
        _repository.DidNotReceiveWithAnyArgs().SaveConfig(default!);
        _changes.ShouldBeEmpty();
    }
}
