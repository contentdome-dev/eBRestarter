using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Components;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Presentation.ObjectArchetypes.Models.DisplayModels;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Components;

/// <summary>
/// The view model polls with the timer of the UI dispatcher, which only ticks when a test fires it. Each update ends
/// with an action that the queueing dispatcher runs when the test asks for it.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ViewModelNetworkTrafficMutationTests
{
    private readonly QueueingUiDispatcher _dispatcher = new();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IInboundPortNetworkInfoProvider _network = Substitute.For<IInboundPortNetworkInfoProvider>();

    public ViewModelNetworkTrafficMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _network.IsNetworkAvailable().Returns(true);
        SetAdapters(("Ethernet", 500, 300), ("WLAN", 700, 100));
    }

    private void SetAdapters(params (string Name, long Received, long Sent)[] adapters)
    {
        _network.RetrieveActiveInterfaces().Returns(adapters.Select(adapter => new NetworkStats(adapter.Name, adapter.Received, adapter.Sent, IsActive: true)).ToList());
    }

    private async Task<ViewModelNetworkTraffic> CreateLoadedAsync()
    {
        ViewModelNetworkTraffic sut = new(_localization, NullLogger<ViewModelNetworkTraffic>.Instance, _network, _dispatcher);
        sut.StopPolling();
        await _dispatcher.RunNextAsync();
        return sut;
    }

    private async Task RefreshAsync(ViewModelNetworkTraffic sut)
    {
        sut.StartPolling();
        sut.StopPolling();
        await _dispatcher.RunNextAsync();
    }

    [Fact]
    public async Task Constructor_ShouldPollEverySecond_OnTheUiTimer()
    {
        using ViewModelNetworkTraffic sut = new(_localization, NullLogger<ViewModelNetworkTraffic>.Instance, _network, _dispatcher);
        await _dispatcher.RunNextAsync();

        ImmediateUiDispatcher.ManualTimer timer = _dispatcher.Timers.ShouldHaveSingleItem();
        timer.Interval.ShouldBe(TimeSpan.FromSeconds(1));
        timer.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task Tick_ShouldRefreshTheCards()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        SetAdapters(("Ethernet", 900, 800), ("WLAN", 700, 100));

        _dispatcher.Timers.ShouldHaveSingleItem().Fire();
        await _dispatcher.RunNextAsync();

        sut.NetworkCards[0].ReceivedData.ShouldBe($"Network_Received: {900L.ToSizeSuffix()}");
        sut.NetworkCards[0].SentData.ShouldBe($"Network_Sent: {800L.ToSizeSuffix()}");
    }

    [Fact]
    public async Task StartPolling_ShouldRestartTheTimer_AfterStopPolling()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        ImmediateUiDispatcher.ManualTimer timer = _dispatcher.Timers.ShouldHaveSingleItem();
        timer.IsRunning.ShouldBeFalse();

        sut.StartPolling();
        await _dispatcher.RunNextAsync();

        timer.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task Dispose_ShouldStopTheTimer_AndIgnoreLaterTicks()
    {
        ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        sut.StartPolling();
        await _dispatcher.RunNextAsync();
        ImmediateUiDispatcher.ManualTimer timer = _dispatcher.Timers.ShouldHaveSingleItem();
        _network.ClearReceivedCalls();

        sut.Dispose();
        timer.Fire();

        timer.IsRunning.ShouldBeFalse();
        _dispatcher.PendingCount.ShouldBe(0);
        _network.DidNotReceive().IsNetworkAvailable();
    }

    [Fact]
    public async Task Constructor_ShouldShowOneCardPerActiveAdapter()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();

        sut.NetworkCards.Count.ShouldBe(2);
        NetworkCardDisplayModel card = sut.NetworkCards[0];
        card.AdapterName.ShouldBe("Network_CardPrefix: Ethernet");
        card.ReceivedData.ShouldBe($"Network_Received: {500L.ToSizeSuffix()}");
        card.SentData.ShouldBe($"Network_Sent: {300L.ToSizeSuffix()}");
        card.ForegroundColor.ShouldBe("#FFFFFF");
        sut.NetworkCards[1].AdapterName.ShouldBe("Network_CardPrefix: WLAN");
    }

    [Fact]
    public async Task Refresh_ShouldUpdateTheExistingCardsInPlace()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        NetworkCardDisplayModel ethernetCard = sut.NetworkCards[0];
        SetAdapters(("Ethernet", 900, 800), ("WLAN", 700, 100));

        await RefreshAsync(sut);

        sut.NetworkCards.Count.ShouldBe(2);
        sut.NetworkCards[0].ShouldBeSameAs(ethernetCard);
        ethernetCard.ReceivedData.ShouldBe($"Network_Received: {900L.ToSizeSuffix()}");
        ethernetCard.SentData.ShouldBe($"Network_Sent: {800L.ToSizeSuffix()}");
    }

    [Fact]
    public async Task Refresh_ShouldRemoveTheCardsOfAdaptersThatAreGone()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        NetworkCardDisplayModel ethernetCard = sut.NetworkCards[0];
        SetAdapters(("Ethernet", 900, 800));

        await RefreshAsync(sut);

        sut.NetworkCards.ShouldHaveSingleItem().ShouldBeSameAs(ethernetCard);
    }

    [Fact]
    public async Task Refresh_ShouldShowASingleOfflineCard_WhenTheNetworkIsUnavailable()
    {
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        _network.IsNetworkAvailable().Returns(false);

        await RefreshAsync(sut);

        NetworkCardDisplayModel card = sut.NetworkCards.ShouldHaveSingleItem();
        card.AdapterName.ShouldBe("Network_CardPrefix: Network_NotAvailable");
        card.ReceivedData.ShouldBe("Network_Received: -");
        card.SentData.ShouldBe("Network_Sent: -");
        card.ForegroundColor.ShouldBe("#FF0000");
        _network.Received(1).RetrieveActiveInterfaces();
    }

    [Fact]
    public async Task Refresh_ShouldKeepTheOfflineCard_WhileTheNetworkStaysUnavailable()
    {
        _network.IsNetworkAvailable().Returns(false);
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        NetworkCardDisplayModel offlineCard = sut.NetworkCards.ShouldHaveSingleItem();

        await RefreshAsync(sut);

        sut.NetworkCards.ShouldHaveSingleItem().ShouldBeSameAs(offlineCard);
    }

    [Fact]
    public async Task Refresh_ShouldShowTheOfflineCard_WhenReadingTheAdaptersFails()
    {
        _network.RetrieveActiveInterfaces().Returns(_ => throw new InvalidOperationException("WMI unavailable"));

        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();

        sut.NetworkCards.ShouldHaveSingleItem().AdapterName.ShouldBe("Network_CardPrefix: Network_NotAvailable");
    }

    [Fact]
    public async Task Refresh_ShouldReplaceTheOfflineCard_WhenTheNetworkIsBack()
    {
        _network.IsNetworkAvailable().Returns(false);
        using ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        _network.IsNetworkAvailable().Returns(true);

        await RefreshAsync(sut);

        sut.NetworkCards.Select(card => card.AdapterName).ShouldBe(new[] { "Network_CardPrefix: Ethernet", "Network_CardPrefix: WLAN" });
    }

    [Fact]
    public async Task StartPolling_ShouldDoNothing_AfterDispose()
    {
        ViewModelNetworkTraffic sut = await CreateLoadedAsync();
        sut.Dispose();

        Should.NotThrow(sut.StartPolling);
        Should.NotThrow(sut.StopPolling);
        Should.NotThrow(sut.Dispose);
    }
}
