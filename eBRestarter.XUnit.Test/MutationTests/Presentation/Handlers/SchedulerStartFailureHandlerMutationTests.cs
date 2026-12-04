using NSubstitute;
using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Handlers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Handlers;

[Trait("Category", "Mutation")]
public sealed class SchedulerStartFailureHandlerMutationTests
{
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    private SchedulerStartFailureHandler Create() => new(_dialogService, _localization);

    [Fact]
    public async Task ShowAsync_ShouldShowTheLocalizedErrorMessage()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => "Text of " + call.Arg<string>());

        await Create().ShowAsync();

        await _dialogService.Received(1).ShowMessageAsync(
            "Text of Startup_SchedulerError_Title",
            "Text of Startup_SchedulerError_Message",
            DialogIcon.Error);
    }

    [Fact]
    public async Task ShowAsync_ShouldShowTheGermanFallbackTexts_WhenTheLocalizationReturnsNoText()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns((string)null!);

        await Create().ShowAsync();

        await _dialogService.Received(1).ShowMessageAsync(
            "Initialisierungsfehler",
            "Der automatische Neustart-Planer konnte nicht gestartet werden. Geplante Neustarts werden nicht ausgeführt.",
            DialogIcon.Error);
    }

    [Fact]
    public async Task ShowAsync_ShouldCompleteOnlyWhenTheUserClosedTheDialog()
    {
        var closed = new TaskCompletionSource();
        _dialogService.ShowMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DialogIcon>()).Returns(closed.Task);

        Task showing = Create().ShowAsync();

        showing.IsCompleted.ShouldBeFalse();
        closed.SetResult();
        await showing.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
