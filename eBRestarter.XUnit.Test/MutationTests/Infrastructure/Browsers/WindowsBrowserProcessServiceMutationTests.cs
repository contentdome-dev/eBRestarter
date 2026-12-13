using System.ComponentModel;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

/// <summary>
/// Processes and WMI are substitutes and the grace period runs on a fake clock: no real process is queried, asked
/// to close or terminated.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class WindowsBrowserProcessServiceMutationTests
{
    private const string ChromePath = @"""C:\Program Files\Google\Chrome\Application\chrome.exe""";
    private const string Executable = "chrome.exe";
    private const string Profile = @"C:\Users\Surf\AppData\Local\Skylar\eBRestarter\BrowserProfiles\Chrome";

    private static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(5);

    private readonly FakeLogger<WindowsBrowserProcessService> _logger = new();
    private readonly IProcessWrapper _processes = Substitute.For<IProcessWrapper>();
    private readonly WindowsBrowserProcessService _sut;
    private readonly FakeTimeProvider _time = new();
    private readonly IWmiQueryWrapper _wmi = Substitute.For<IWmiQueryWrapper>();

    public WindowsBrowserProcessServiceMutationTests()
    {
        _sut = new WindowsBrowserProcessService(_logger, _processes, _wmi, _time);
        _processes.GetProcessesByName("chrome").Returns(_ => [Substitute.For<IProcess>()]);
    }

    public static TheoryData<Exception> WmiFailures => new()
    {
        new ManagementException("WMI failed"),
        new COMException("The RPC server is unavailable."),
        new UnauthorizedAccessException("Access denied"),
    };

    public static TheoryData<Exception> WaitFailures => new()
    {
        new InvalidOperationException("No process is associated with this object."),
        new Win32Exception(5, "Access is denied."),
    };

    [Fact]
    public void FindProfileProcesses_ShouldReturnOnlyTheProcessesThatUseTheProfile()
    {
        CommandLines(
            (101u, $"{ChromePath} --user-data-dir=\"{Profile}\" --no-first-run"),
            (102u, $"{ChromePath} --type=renderer"),
            (103u, null),
            (104u, $"{ChromePath} --type=gpu-process --user-data-dir=\"{Profile.ToUpperInvariant()}\""));

        _sut.FindProfileProcesses(Executable, Profile).ShouldBe(new[] { 101, 104 });
    }

    [Fact]
    public void FindProfileProcesses_ShouldIgnoreProfilesWhosePathOnlyStartsWithTheProfile()
    {
        CommandLines(
            (101u, $"{ChromePath} --user-data-dir=\"{Profile}2\""),
            (102u, $"{ChromePath} --user-data-dir=\"{Profile}_Backup\" --no-first-run"),
            (103u, $"{ChromePath} --user-data-dir=\"{Profile}\""));

        _sut.FindProfileProcesses(Executable, Profile).ShouldBe(new[] { 103 });
    }

    [Theory]
    [InlineData("--user-data-dir={0}")]
    [InlineData("--user-data-dir={0} --no-first-run")]
    [InlineData("--user-data-dir={0}\t--no-first-run")]
    [InlineData("--user-data-dir='{0}'")]
    [InlineData("--user-data-dir=\"{0}\\\"")]
    [InlineData("--user-data-dir={0}/ --no-first-run")]
    [InlineData("--user-data-dir=\"{0}2\" --profile-directory=\"{0}\"")]
    public void FindProfileProcesses_ShouldFindTheProfile_WhereverItsPathEnds(string argumentsPattern)
    {
        CommandLines((101u, $"{ChromePath} {string.Format(CultureInfo.InvariantCulture, argumentsPattern, Profile)}"));

        _sut.FindProfileProcesses(Executable, Profile).ShouldBe(new[] { 101 });
    }

    [Fact]
    public void FindProfileProcesses_ShouldFindTheProfile_AtTheStartOfTheCommandLine()
    {
        CommandLines((101u, $"{Profile} --no-first-run"));

        _sut.FindProfileProcesses(Executable, Profile).ShouldBe(new[] { 101 });
    }

    [Fact]
    public void FindProfileProcesses_ShouldIgnoreAProfileThatIsOnlyPartOfALongerName_AtEveryPlaceInTheLine()
    {
        CommandLines((101u, $"{ChromePath} --user-data-dir=\"{Profile}2\" --log=\"{Profile}.log\""));

        _sut.FindProfileProcesses(Executable, Profile).ShouldBeEmpty();
    }

    [Fact]
    public void FindProfileProcesses_ShouldIgnoreATrailingSeparatorOfTheProfile()
    {
        CommandLines((101u, $"{ChromePath} --user-data-dir=\"{Profile}\""));

        _sut.FindProfileProcesses(Executable, Profile + Path.DirectorySeparatorChar).ShouldBe(new[] { 101 });
    }

    [Fact]
    public void FindProfileProcesses_ShouldAskWmiForTheIdAndCommandLineOfTheBrowserProcesses()
    {
        CommandLines();

        _sut.FindProfileProcesses(Executable, Profile);

        _wmi.Received(1).Query(
            "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'chrome.exe'",
            Arg.Is<IReadOnlyList<string>>(names => names.SequenceEqual(new[] { "ProcessId", "CommandLine" })));
    }

    [Fact]
    public void FindProfileProcesses_ShouldEscapeQuotesInTheExecutableName()
    {
        _processes.GetProcessesByName("o'brien").Returns(_ => [Substitute.For<IProcess>()]);
        CommandLines();

        _sut.FindProfileProcesses("o'brien.exe", Profile);

        _wmi.Received(1).Query("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'o''brien.exe'", Arg.Any<IReadOnlyList<string>>());
    }

    [Fact]
    public void FindProfileProcesses_ShouldNotAskWmi_WhenNoProcessOfTheBrowserRuns()
    {
        _processes.GetProcessesByName("chrome").Returns(_ => []);

        _sut.FindProfileProcesses(Executable, Profile).ShouldBeEmpty();

        _wmi.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void FindProfileProcesses_ShouldReleaseTheProcessesOfThePreCheck()
    {
        IProcess first = Substitute.For<IProcess>();
        IProcess second = Substitute.For<IProcess>();
        _processes.GetProcessesByName("chrome").Returns([first, second]);
        CommandLines();

        _sut.FindProfileProcesses(Executable, Profile);

        first.Received(1).Dispose();
        second.Received(1).Dispose();
    }

    [Theory]
    [MemberData(nameof(WmiFailures))]
    public void FindProfileProcesses_ShouldReportAnUnknownStateAndWarn_WhenWmiFails(Exception failure)
    {
        _wmi.Query(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>()).Throws(failure);

        _sut.FindProfileProcesses(Executable, Profile).ShouldBeNull();

        FakeLogRecord entry = _logger.Collector.GetSnapshot().ShouldHaveSingleItem();
        entry.Id.Id.ShouldBe(LogEventIds.Browser.BrowserProcessQueryFailed);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Exception.ShouldBeSameAs(failure);
    }

    [Fact]
    public void FindProfileProcesses_ShouldPassOnOtherErrors()
    {
        _wmi.Query(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>()).Throws(new InvalidOperationException("unexpected"));

        Should.Throw<InvalidOperationException>(() => _sut.FindProfileProcesses(Executable, Profile));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FindProfileProcesses_ShouldThrowArgumentException_WhenTheExecutableIsMissing(string? executable)
    {
        Should.Throw<ArgumentException>(() => _sut.FindProfileProcesses(executable!, Profile));

        _processes.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FindProfileProcesses_ShouldThrowArgumentException_WhenTheProfileIsMissing(string? profile)
    {
        Should.Throw<ArgumentException>(() => _sut.FindProfileProcesses(Executable, profile!));

        _processes.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CloseAsync_ShouldOnlyAskTheProcessesToClose_WhenTheyExitWithinTheGracePeriod()
    {
        IProcess first = ClosingProcess(7);
        IProcess second = ClosingProcess(8);

        await _sut.CloseAsync(new[] { 7, 8 }, GracePeriod, TestContext.Current.CancellationToken);

        foreach (IProcess? process in new[] { first, second })
        {
            process.Received(1).CloseMainWindow();
            process.DidNotReceiveWithAnyArgs().Kill(default);
            process.Received(1).Dispose();
        }

        _logger.Collector.GetSnapshot().Select(entry => (entry.Id.Id, entry.Level, entry.Message)).ShouldBe(new[]
        {
            (LogEventIds.Browser.BrowserCloseRequested, LogLevel.Debug, "Requested browser process 7 to close its main window."),
            (LogEventIds.Browser.BrowserCloseRequested, LogLevel.Debug, "Requested browser process 8 to close its main window."),
        });
    }

    [Fact]
    public async Task CloseAsync_ShouldTerminateTheProcessTree_OnlyAfterTheGracePeriod()
    {
        IProcess process = HangingProcess(7);

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);

        _time.Advance(GracePeriod - TimeSpan.FromTicks(1));
        closing.IsCompleted.ShouldBeFalse();
        process.DidNotReceiveWithAnyArgs().Kill(default);

        _time.Advance(TimeSpan.FromTicks(1));
        await closing;

        Received.InOrder(() =>
        {
            process.CloseMainWindow();
            process.Kill(true);
            process.Dispose();
        });
        FakeLogRecord entry = _logger.Collector.GetSnapshot().Last();
        entry.Id.Id.ShouldBe(LogEventIds.Browser.BrowserForceTerminated);
        entry.Level.ShouldBe(LogLevel.Information);
        entry.Message.ShouldBe("Browser process 7 did not close within the grace period and was terminated.");
    }

    [Fact]
    public async Task CloseAsync_ShouldSkipAProcessThatHasAlreadyExited()
    {
        _processes.GetProcessById(6).Throws(new ArgumentException("Process with an Id of 6 is not running."));
        IProcess process = ClosingProcess(7);

        await _sut.CloseAsync(new[] { 6, 7 }, GracePeriod, TestContext.Current.CancellationToken);

        process.Received(1).CloseMainWindow();
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAsync_ShouldNeitherCloseNorTerminateAProcessThatExitsBeforeTheRequest()
    {
        IProcess process = Substitute.For<IProcess>();
        process.HasExited.Returns(true);
        process.WaitForExitAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _processes.GetProcessById(7).Returns(process);

        await _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);

        process.DidNotReceive().CloseMainWindow();
        process.DidNotReceiveWithAnyArgs().Kill(default);
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAsync_ShouldNotLogACloseRequest_WhenTheProcessHasNoWindow()
    {
        IProcess process = ClosingProcess(7);
        process.CloseMainWindow().Returns(false);

        await _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);

        _logger.Collector.Count.ShouldBe(0);
    }

    [Fact]
    public async Task CloseAsync_ShouldContinue_WhenAProcessExitsDuringTheCloseRequest()
    {
        IProcess exiting = ClosingProcess(7);
        exiting.CloseMainWindow().Throws(new InvalidOperationException("Process has exited."));
        IProcess other = ClosingProcess(8);

        await _sut.CloseAsync(new[] { 7, 8 }, GracePeriod, TestContext.Current.CancellationToken);

        other.Received(1).CloseMainWindow();
        exiting.Received(1).Dispose();
        other.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAsync_ShouldWarnAndTerminateTheOthers_WhenTerminatingAProcessFails()
    {
        Win32Exception failure = new(5, "Access is denied.");
        IProcess protectedProcess = HangingProcess(7);
        protectedProcess.When(process => process.Kill(true)).Throw(failure);
        IProcess other = HangingProcess(8);

        Task closing = _sut.CloseAsync(new[] { 7, 8 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);
        await closing;

        other.Received(1).Kill(true);
        FakeLogRecord entry = _logger.Collector.GetSnapshot().Single(record => record.Id.Id == LogEventIds.Browser.BrowserTerminationFailed);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Exception.ShouldBeSameAs(failure);
        entry.Message.ShouldBe("Terminating browser process 7 failed.");
    }

    [Fact]
    public async Task CloseAsync_ShouldIgnoreAProcessThatExitsWhileItIsTerminated()
    {
        IProcess process = HangingProcess(7);
        process.When(candidate => candidate.Kill(true)).Throw(new InvalidOperationException("Process has exited."));

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);
        await closing;

        _logger.Collector.GetSnapshot().ShouldNotContain(record => record.Level > LogLevel.Debug);
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAsync_ShouldStopWithoutTerminating_WhenTheCallerCancels()
    {
        IProcess process = HangingProcess(7);
        using CancellationTokenSource cancellation = new();

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, cancellation.Token);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(closing);
        process.DidNotReceiveWithAnyArgs().Kill(default);
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAsync_ShouldThrowArgumentNullException_WhenTheIdsAreMissing()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.CloseAsync(null!, GracePeriod, TestContext.Current.CancellationToken));
    }

    private void CommandLines(params (uint ProcessId, string? CommandLine)[] processes)
    {
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows = processes
            .Select(process => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
            {
                ["ProcessId"] = process.ProcessId,
                ["CommandLine"] = process.CommandLine,
            })
            .ToList();

        _wmi.Query(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>()).Returns(rows);
    }

    /// <summary>A process with a main window that exits when it is asked to close.</summary>
    private IProcess ClosingProcess(int id)
    {
        IProcess process = Substitute.For<IProcess>();
        process.Id.Returns(id);
        process.HasExited.Returns(false, true);
        process.CloseMainWindow().Returns(true);
        process.WaitForExitAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _processes.GetProcessById(id).Returns(process);

        return process;
    }

    /// <summary>A process with a main window that keeps running until it is terminated, and then ends.</summary>
    private IProcess HangingProcess(int id, bool endsWhenTerminated = true)
    {
        IProcess process = Substitute.For<IProcess>();
        TaskCompletionSource terminated = new(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Id.Returns(id);
        process.HasExited.Returns(false);
        process.CloseMainWindow().Returns(true);
        process.When(candidate => candidate.Kill(true)).Do(_ =>
        {
            if (endsWhenTerminated)
            {
                terminated.TrySetResult();
            }
        });
        process.WaitForExitAsync(Arg.Any<CancellationToken>()).Returns(call => terminated.Task.WaitAsync(call.Arg<CancellationToken>()));
        _processes.GetProcessById(id).Returns(process);

        return process;
    }

    [Fact]
    public async Task CloseAsync_ShouldWaitUntilATerminatedProcessHasEnded()
    {
        IProcess process = HangingProcess(7);

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);
        await closing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            process.WaitForExitAsync(Arg.Any<CancellationToken>());
            process.Kill(true);
            process.WaitForExitAsync(Arg.Any<CancellationToken>());
            process.Dispose();
        });
    }

    [Fact]
    public async Task CloseAsync_ShouldStopWaitingAfterFiveSeconds_WhenATerminatedProcessDoesNotEnd()
    {
        IProcess process = HangingProcess(7, endsWhenTerminated: false);

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);

        // The second wait belongs to the termination; its five seconds start when it begins.
        await WaitUntilAsync(() => process.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IProcess.WaitForExitAsync)) == 2);
        _time.Advance(TimeSpan.FromSeconds(5) - TimeSpan.FromTicks(1));
        closing.IsCompleted.ShouldBeFalse();

        _time.Advance(TimeSpan.FromTicks(1));

        await closing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CloseAsync_ShouldNotWaitForAProcessThatCouldNotBeTerminated()
    {
        IProcess process = HangingProcess(7, endsWhenTerminated: false);
        process.When(candidate => candidate.Kill(true)).Throw(new Win32Exception(5, "Access is denied."));

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);

        await closing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(WaitFailures))]
    public async Task CloseAsync_ShouldEnd_WhenATerminatedProcessCannotBeWaitedFor(Exception failure)
    {
        IProcess process = HangingProcess(7, endsWhenTerminated: false);
        TaskCompletionSource neverEnds = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int waits = 0;
        process.WaitForExitAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            waits++;
            if (waits == 1)
            {
                return neverEnds.Task.WaitAsync(call.Arg<CancellationToken>());
            }

            return Task.FromException(failure);
        });

        Task closing = _sut.CloseAsync(new[] { 7 }, GracePeriod, TestContext.Current.CancellationToken);
        _time.Advance(GracePeriod);

        await closing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        process.Received(1).Kill(true);
        waits.ShouldBe(2);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(10);
        }
    }
}
