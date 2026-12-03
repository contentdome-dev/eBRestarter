using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// The browser factory is a substitute, so the discovery never looks at the browsers installed on this machine.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsBrowserDiscoveryProviderMutationTests
{
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(30);

    private readonly IOutboundPortBrowserFactory _browserFactory = Substitute.For<IOutboundPortBrowserFactory>();
    private readonly FakeTimeProvider _timeProvider = new();

    public AdapterWindowsBrowserDiscoveryProviderMutationTests()
    {
        var browser = Substitute.For<IOutboundPortBrowser>();
        browser.IsInstalled.Returns(true);
        browser.BrowserVersion.Returns("1.0");
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(browser);
    }

    [Fact]
    public async Task FindInstalledBrowsersAsync_ShouldDiscoverAgain_WhenTheCacheIsExactlyThirtySecondsOld()
    {
        using var sut = CreateSut();
        await sut.FindInstalledBrowsersAsync();

        _timeProvider.Advance(TimeSpan.FromSeconds(30));
        await sut.FindInstalledBrowsersAsync();

        sut.CacheMisses.ShouldBe(2);
        sut.CacheHits.ShouldBe(0);
    }

    [Fact]
    public async Task FindInstalledBrowsersAsync_ShouldUseTheCache_ShortlyBeforeItExpires()
    {
        using var sut = CreateSut();
        await sut.FindInstalledBrowsersAsync();

        _timeProvider.Advance(TimeSpan.FromSeconds(30) - TimeSpan.FromTicks(1));
        await sut.FindInstalledBrowsersAsync();

        sut.CacheMisses.ShouldBe(1);
        sut.CacheHits.ShouldBe(1);
    }

    [Fact]
    public async Task FindInstalledBrowsersAsync_ShouldLetAWaitingCallerUseTheResultOfTheRunningDiscovery()
    {
        using var discoveryStarted = new SemaphoreSlim(0);
        using var releaseDiscovery = new SemaphoreSlim(0);
        var browser = Substitute.For<IOutboundPortBrowser>();
        _browserFactory.Create(Arg.Any<BrowserType>()).Returns(_ =>
        {
            discoveryStarted.Release();
            releaseDiscovery.Wait(SignalTimeout).ShouldBeTrue();
            return browser;
        });
        using var sut = CreateSut();

        var first = Task.Run(sut.FindInstalledBrowsersAsync, TestContext.Current.CancellationToken);
        (await discoveryStarted.WaitAsync(SignalTimeout, TestContext.Current.CancellationToken)).ShouldBeTrue();
        var second = sut.FindInstalledBrowsersAsync();
        second.IsCompleted.ShouldBeFalse();
        releaseDiscovery.Release(Enum.GetValues<BrowserType>().Length);
        var results = await Task.WhenAll(first, second).WaitAsync(SignalTimeout, TestContext.Current.CancellationToken);

        results[1].ShouldBeSameAs(results[0]);
        sut.CacheMisses.ShouldBe(1);
        sut.CacheHits.ShouldBe(1);
        _browserFactory.Received(Enum.GetValues<BrowserType>().Length).Create(Arg.Any<BrowserType>());
    }

    [Fact]
    public async Task FindInstalledBrowsersAsync_ShouldThrowObjectDisposedException_AfterDispose()
    {
        var sut = CreateSut();

        sut.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(() => sut.FindInstalledBrowsersAsync());
    }

    private AdapterWindowsBrowserDiscoveryProvider CreateSut() =>
        new(_browserFactory, NullLogger<AdapterWindowsBrowserDiscoveryProvider>.Instance, _timeProvider);
}
