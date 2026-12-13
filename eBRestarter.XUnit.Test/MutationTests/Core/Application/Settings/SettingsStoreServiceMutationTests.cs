using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;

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
        AppConfig first = _sut.Current;
        AppConfig second = _sut.Current;

        second.ShouldBeSameAs(first);
        _repository.Received(1).LoadConfig();
    }

    [Fact]
    public void Update_ShouldBuildOnTheLatestChangeInsteadOfReloading()
    {
        _sut.Current.Username.ShouldBe("Stored");

        _sut.Update(config => config with { Username = "First" });
        AppConfig updated = _sut.Update(config => config with { Settings = config.Settings with { Language = 1 } });

        updated.Username.ShouldBe("First");
        updated.Settings.Language.ShouldBe(1);
        _sut.Current.ShouldBe(updated);
        _repository.Received(1).LoadConfig();
    }

    [Fact]
    public void Update_ShouldNeitherSaveNorNotify_WhenNothingChanged()
    {
        AppConfig current = _sut.Current;

        AppConfig result = _sut.Update(config => config with { });

        result.ShouldBeSameAs(current);
        _repository.DidNotReceiveWithAnyArgs().SaveConfig(default!);
        _changes.ShouldBeEmpty();
    }

    [Fact]
    public void Update_ShouldSaveAndNotify_WhenSomethingChanged()
    {
        AppConfig updated = _sut.Update(config => config with { Username = "Changed" });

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
        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => _sut.Update(_ => null!));

        exception.Message.ShouldNotBeNullOrWhiteSpace();
        _repository.DidNotReceiveWithAnyArgs().SaveConfig(default!);
        _changes.ShouldBeEmpty();
    }

    [Fact]
    public void Update_ShouldApplyAndNotifyTheChange_AndReportThatItWasNotSaved_WhenTheFileCannotBeWritten()
    {
        InvalidOperationException saveFailure = new("locked");
        _repository.When(repository => repository.SaveConfig(Arg.Any<AppConfig>())).Throw(saveFailure);

        SettingsNotSavedException exception = Should.Throw<SettingsNotSavedException>(() => _sut.Update(config => config with { Username = "Changed" }));

        exception.InnerException.ShouldBeSameAs(saveFailure);
        exception.Message.ShouldNotBeNullOrWhiteSpace();
        _sut.Current.Username.ShouldBe("Changed");
        _changes.ShouldHaveSingleItem().Username.ShouldBe("Changed");
    }

    [Fact]
    public void Update_ShouldRaiseSaveFailed_AfterChanged_WithTheExceptionItThrows()
    {
        List<string> events = new();
        SettingsNotSavedException? reported = null;
        _sut.Changed += (_, _) => events.Add("Changed");
        _sut.SaveFailed += (_, exception) =>
        {
            events.Add("SaveFailed");
            reported = exception;
        };
        _repository.When(repository => repository.SaveConfig(Arg.Any<AppConfig>())).Throw(new InvalidOperationException("locked"));

        SettingsNotSavedException thrown = Should.Throw<SettingsNotSavedException>(() => _sut.Update(config => config with { Username = "Changed" }));

        reported.ShouldBeSameAs(thrown);
        events.ShouldBe(["Changed", "SaveFailed"]);
    }

    [Fact]
    public void Update_ShouldNotRaiseSaveFailed_WhenTheFileIsWritten()
    {
        int failures = 0;
        _sut.SaveFailed += (_, _) => failures++;

        _sut.Update(config => config with { Username = "Changed" });

        failures.ShouldBe(0);
    }

    [Fact]
    public void Update_ShouldKeepTheSettingsAndNotNotify_WhenSavingFailsUnexpectedly()
    {
        int failures = 0;
        _sut.SaveFailed += (_, _) => failures++;
        _repository.When(repository => repository.SaveConfig(Arg.Any<AppConfig>())).Throw(new FormatException("bug"));

        Should.Throw<FormatException>(() => _sut.Update(config => config with { Username = "Changed" }));

        _sut.Current.Username.ShouldBe("Stored");
        _changes.ShouldBeEmpty();
        failures.ShouldBe(0);
    }
}
