using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Handlers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Handlers;

[Trait("Category", "Mutation")]
public sealed class UnhandledUiExceptionHandlerMutationTests
{
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly QueueingUiDispatcher _dispatcher = new();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly FakeLogger<UnhandledUiExceptionHandler> _logger = new();
    private readonly InMemoryAppConfigRepository _repository;
    private readonly IInboundPortSettingsStore _store;

    public UnhandledUiExceptionHandlerMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        (_store, _repository) = InMemoryAppConfigRepository.CreateStore(new AppConfig());
    }

    private UnhandledUiExceptionHandler Create() => new(_dialogService, _localization, _logger, _store, _dispatcher);

    public static TheoryData<Exception> FailuresOfTheSurroundings => new()
    {
        new IOException("The file is in use."),
        new UnauthorizedAccessException("Access denied."),
        new Win32Exception(5),
        new HttpRequestException("No connection."),
        new TimeoutException("Too slow."),
        new InvalidOperationException("Failed to save configuration.", new IOException("locked")),
    };

    [Theory]
    [MemberData(nameof(FailuresOfTheSurroundings))]
    public async Task TryHandle_ShouldKeepTheAppRunning_AndShowTheGeneralError_ForAFailureOfTheSurroundings(Exception exception)
    {
        Create().TryHandle(exception).ShouldBeTrue();

        await _dispatcher.RunNextAsync();
        await _dialogService.Received(1).ShowMessageAsync("General_Error", "General_UnexpectedErrorSeeLog", DialogIcon.Error);
        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.UserInterface.UiExceptionRecovered);
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Exception.ShouldBeSameAs(exception);
    }

    [Fact]
    public async Task TryHandle_ShouldSayThatTheSettingIsNotSaved_WhenTheSettingsFileIsLocked()
    {
        SettingsNotSavedException exception = new("not saved", new InvalidOperationException("locked"));

        Create().TryHandle(exception).ShouldBeTrue();

        await _dispatcher.RunNextAsync();
        await _dialogService.Received(1).ShowMessageAsync("Settings_NotSaved_Title", "Settings_NotSaved_Message", DialogIcon.Warning);
    }

    [Fact]
    public async Task TryHandle_ShouldFindASettingsFailureInsideAnotherException()
    {
        InvalidOperationException exception = new("binding", new SettingsNotSavedException());

        Create().TryHandle(exception).ShouldBeTrue();

        await _dispatcher.RunNextAsync();
        await _dialogService.Received(1).ShowMessageAsync("Settings_NotSaved_Title", "Settings_NotSaved_Message", DialogIcon.Warning);
    }

    [Theory]
    [InlineData(typeof(NullReferenceException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(ArgumentException))]
    public void TryHandle_ShouldLetAProgrammingErrorEndTheApp(Type exceptionType)
    {
        Exception exception = (Exception)Activator.CreateInstance(exceptionType)!;

        Create().TryHandle(exception).ShouldBeFalse();

        _dispatcher.PendingCount.ShouldBe(0);
        _logger.Collector.GetSnapshot().ShouldBeEmpty();
    }

    [Fact]
    public async Task TryHandle_ShouldShowOnlyOneMessage_WhileTheFirstIsStillOpen()
    {
        TaskCompletionSource closed = new();
        _dialogService.ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>()).Returns(closed.Task);
        UnhandledUiExceptionHandler sut = Create();

        sut.TryHandle(new SettingsNotSavedException()).ShouldBeTrue();
        sut.TryHandle(new SettingsNotSavedException()).ShouldBeTrue();
        await _dispatcher.RunNextAsync();

        _dispatcher.PendingCount.ShouldBe(0);
        closed.SetResult();
        sut.TryHandle(new SettingsNotSavedException()).ShouldBeTrue();
        await _dispatcher.RunNextAsync();
        await _dialogService.Received(2).ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>());
    }

    [Fact]
    public void TryHandle_ShouldShowTheNextMessage_WhenTheUiThreadIsGone()
    {
        IUiDispatcher dispatcher = Substitute.For<IUiDispatcher>();
        dispatcher.TryEnqueue(Arg.Any<Action>()).Returns(false, true);
        UnhandledUiExceptionHandler sut = new(_dialogService, _localization, _logger, _store, dispatcher);

        sut.TryHandle(new IOException("first")).ShouldBeTrue();
        sut.TryHandle(new IOException("second")).ShouldBeTrue();

        dispatcher.Received(2).TryEnqueue(Arg.Any<Action>());
    }

    [Fact]
    public async Task FailedSave_ShouldSayThatTheSettingIsNotSaved_AndLogIt_WhereverTheChangeCameFrom()
    {
        Create().StartReportingFailedSaves();
        _repository.FailSaves = true;

        SettingsNotSavedException thrown = Should.Throw<SettingsNotSavedException>(() => _store.Update(config => config with { Username = "Changed" }));

        await _dispatcher.RunNextAsync();
        await _dialogService.Received(1).ShowMessageAsync("Settings_NotSaved_Title", "Settings_NotSaved_Message", DialogIcon.Warning);
        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Configuration.ConfigurationSaveFailed);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Exception.ShouldBeSameAs(thrown);
    }

    [Fact]
    public async Task FailedSave_ShouldBeReportedOnce_WhenReportingIsStartedTwice_AndTheExceptionAlsoReachesTheUiThread()
    {
        UnhandledUiExceptionHandler sut = Create();
        sut.StartReportingFailedSaves();
        sut.StartReportingFailedSaves();
        _repository.FailSaves = true;

        SettingsNotSavedException thrown = Should.Throw<SettingsNotSavedException>(() => _store.Update(config => config with { Username = "Changed" }));
        sut.TryHandle(thrown).ShouldBeTrue();

        await _dispatcher.RunNextAsync();
        _dispatcher.PendingCount.ShouldBe(0);
        await _dialogService.Received(1).ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>());
        _logger.Collector.GetSnapshot().Count(entry => entry.Id.Id == LogEventIds.Configuration.ConfigurationSaveFailed).ShouldBe(1);
    }

    [Fact]
    public void FailedSave_ShouldNotBeReported_BeforeReportingStarts()
    {
        Create();
        _repository.FailSaves = true;

        Should.Throw<SettingsNotSavedException>(() => _store.Update(config => config with { Username = "Changed" }));

        _dispatcher.PendingCount.ShouldBe(0);
        _logger.Collector.GetSnapshot().ShouldBeEmpty();
    }

    [Fact]
    public void TryHandle_ShouldRejectAMissingException()
    {
        Should.Throw<ArgumentNullException>(() => Create().TryHandle(null!));
    }
}
