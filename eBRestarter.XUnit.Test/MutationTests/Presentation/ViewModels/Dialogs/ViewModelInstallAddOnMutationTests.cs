using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Dialogs;

[Trait("Category", "Mutation")]
public sealed class ViewModelInstallAddOnMutationTests
{
    private const int SupportedBrowserCount = 5;

    private readonly IInboundPortBrowserCatalog _browserCatalog = Substitute.For<IInboundPortBrowserCatalog>();
    private readonly QueueingUiDispatcher _dispatcher = new();

    public ViewModelInstallAddOnMutationTests()
    {
        _browserCatalog.Describe(Arg.Any<BrowserType>()).Returns(call => new BrowserInfo { Name = call.Arg<BrowserType>().ToString() });
        _browserCatalog.RetrieveAddonState(Arg.Any<BrowserType>()).Returns(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: false));
    }

    private ImmediateUiDispatcher.ManualTimer Timer => _dispatcher.Timers.ShouldHaveSingleItem();

    private async Task<ViewModelInstallAddOn> CreateRefreshedAsync()
    {
        ViewModelInstallAddOn sut = new(_browserCatalog, Substitute.For<ILocalizationProvider>(), NullLoggerFactory.Instance, _dispatcher);
        await _dispatcher.RunNextAsync(SupportedBrowserCount);
        return sut;
    }

    /// <summary>
    /// Fires a tick whose handler waits for its refreshes under <paramref name="context"/>. The probes are held until
    /// the handler has started waiting, so its end is a continuation that only runs when the test runs it.
    /// </summary>
    private void FireHeldTick(ManualSynchronizationContext context)
    {
        ManualResetEventSlim probesMayRun = new(false);
        _browserCatalog.RetrieveAddonState(Arg.Any<BrowserType>()).Returns(_ =>
        {
            probesMayRun.Wait(TimeSpan.FromSeconds(5));
            return new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: false);
        });

        context.Run(Timer.Fire);
        probesMayRun.Set();
    }

    [Fact]
    public async Task Constructor_ShouldListEverySupportedBrowser()
    {
        ViewModelInstallAddOn sut = await CreateRefreshedAsync();

        sut.Browsers.Select(browser => browser.BrowserName).ShouldBe(new[] { "Brave", "Chrome", "Edge", "Firefox", "Vivaldi" });
        sut.Browsers.ShouldAllBe(browser => browser.IsButtonEnabled);
    }

    [Fact]
    public async Task Constructor_ShouldStartTheRefreshTimer()
    {
        await CreateRefreshedAsync();

        Timer.IsRunning.ShouldBeTrue();
        Timer.Interval.ShouldBe(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Tick_ShouldRefreshEveryBrowser()
    {
        ViewModelInstallAddOn sut = await CreateRefreshedAsync();
        _browserCatalog.RetrieveAddonState(Arg.Any<BrowserType>()).Returns(new BrowserAddonState(IsBrowserInstalled: true, IsAddonInstalled: true));

        Timer.Fire();
        await _dispatcher.RunNextAsync(SupportedBrowserCount);

        sut.Browsers.ShouldAllBe(browser => browser.AddonStatusIcon == "✓");
        _browserCatalog.Received(2).RetrieveAddonState(BrowserType.Vivaldi);
    }

    [Fact]
    public async Task Tick_ShouldRefreshAgain_AfterThePreviousRefreshHasFinished()
    {
        await CreateRefreshedAsync();
        ManualSynchronizationContext context = new();
        FireHeldTick(context);
        await _dispatcher.RunNextAsync(SupportedBrowserCount);
        await context.RunNextAsync();

        Timer.Fire();
        await _dispatcher.RunNextAsync(SupportedBrowserCount);

        _browserCatalog.Received(3).RetrieveAddonState(BrowserType.Brave);
    }

    [Fact]
    public async Task Tick_ShouldBeSkipped_WhileThePreviousRefreshHasNotFinished()
    {
        await CreateRefreshedAsync();
        ManualSynchronizationContext context = new();
        FireHeldTick(context);
        await _dispatcher.RunNextAsync(SupportedBrowserCount);

        Timer.Fire();

        await context.RunNextAsync();

        Timer.Fire();
        await _dispatcher.RunNextAsync(SupportedBrowserCount);

        _browserCatalog.Received(3).RetrieveAddonState(BrowserType.Brave);
    }

    [Fact]
    public async Task Dispose_ShouldStopTheTimer()
    {
        ViewModelInstallAddOn sut = await CreateRefreshedAsync();

        sut.Dispose();
        Timer.Fire();

        Timer.IsRunning.ShouldBeFalse();
        _dispatcher.PendingCount.ShouldBe(0);
        _browserCatalog.Received(1).RetrieveAddonState(BrowserType.Brave);
    }
}
