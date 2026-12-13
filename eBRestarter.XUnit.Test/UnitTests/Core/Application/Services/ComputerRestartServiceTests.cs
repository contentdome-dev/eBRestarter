using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using Xunit;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Common.Ports.Outbound;
using eBRestarter.Application.ComputerRestart.BehavioralComponents.Services;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.UnitTests.Core.Application.Services
{
    [Trait("Category", "Unit")]
    public class ComputerRestartServiceTests : IDisposable
    {
        private readonly IOutboundPortApplicationLifetime _applicationLifetimeMock;
        private readonly IOutboundPortEVisitorConfigRepository _configServiceMock;
        private readonly FakeLogger<ComputerRestartService> _loggerMock;
        private readonly IOutboundPortOsProcessControl _processServiceMock;
        private readonly FakeTimeProvider _fakeTimeProvider;
        private readonly ComputerRestartService _sut;

        public ComputerRestartServiceTests()
        {
            _applicationLifetimeMock = Substitute.For<IOutboundPortApplicationLifetime>();
            _configServiceMock = Substitute.For<IOutboundPortEVisitorConfigRepository>();
            _loggerMock = new FakeLogger<ComputerRestartService>();
            _processServiceMock = Substitute.For<IOutboundPortOsProcessControl>();
            _fakeTimeProvider = new FakeTimeProvider();

            AppConfig appConfig = new()
            {
                Computer = new ComputerRestartSettings()
            };
            _configServiceMock.LoadConfig().Returns(appConfig);

            _sut = new ComputerRestartService(
                _applicationLifetimeMock,
                new SettingsStoreService(_configServiceMock),
                _loggerMock,
                _processServiceMock,
                _fakeTimeProvider);
        }

        [Fact]
        public async Task StartScheduler_WhenStoppedGracefully_StopsWithoutFaultLogging()
        {
            _sut.StartScheduler();

            _fakeTimeProvider.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20);

            await _sut.StopSchedulerAsync();

            IReadOnlyList<FakeLogRecord> records = _loggerMock.Collector.GetSnapshot();
            records.ShouldNotContain(entry =>
                entry.Level == LogLevel.Error
                && entry.Id.Id == LogEventIds.RestarterCycle.RestartSchedulerLoopFaulted);

            records.ShouldContain(entry =>
                entry.Level == LogLevel.Information
                && entry.Id.Id == LogEventIds.RestarterCycle.RestartSchedulerStopped
                && entry.Message.Contains("Computer Restart Scheduler stopped."));
        }

        [Fact]
        public async Task StopSchedulerAsync_WhenCalledMultipleTimes_IsIdempotent()
        {
            _sut.StartScheduler();
            await _sut.StopSchedulerAsync();
            await _sut.StopSchedulerAsync();

            _loggerMock.Collector.GetSnapshot().Count(entry =>
                entry.Level == LogLevel.Information
                && entry.Id.Id == LogEventIds.RestarterCycle.RestartSchedulerStopped
                && entry.Message.Contains("Computer Restart Scheduler stopped.")).ShouldBe(1);
        }

        [Fact]
        public async Task LoopAsync_WhenATickFails_LogsTheFailureAndKeepsTheLoopRunning()
        {
            // Signalled by the configuration load itself, so the test does not depend on how fast the loop runs.
            TaskCompletionSource loadAttempted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _configServiceMock.LoadConfig().Returns(_ =>
            {
                loadAttempted.TrySetResult();
                throw new InvalidOperationException("Config database unavailable");
            });

            _sut.StartScheduler();

            _fakeTimeProvider.Advance(TimeSpan.FromSeconds(31));
            await loadAttempted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await _sut.StopSchedulerAsync();

            IReadOnlyList<FakeLogRecord> records = _loggerMock.Collector.GetSnapshot();
            records.Count(entry =>
                entry.Level == LogLevel.Error
                && entry.Id.Id == LogEventIds.RestarterCycle.RestartCheckFailed
                && entry.Exception is InvalidOperationException).ShouldBe(1);
            records.ShouldNotContain(entry =>
                entry.Level == LogLevel.Error
                && entry.Id.Id == LogEventIds.RestarterCycle.RestartSchedulerLoopFaulted);
        }

        public void Dispose()
        {
            _sut.Dispose();
        }
    }
}
