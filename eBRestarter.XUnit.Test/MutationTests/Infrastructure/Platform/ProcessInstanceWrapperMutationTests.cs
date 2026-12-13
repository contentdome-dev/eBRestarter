using System.Diagnostics;
using Shouldly;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Wraps only child processes that the test starts itself: console programs of Windows without a window (cmd.exe and
/// ping.exe against localhost). The test keeps its own handle to every child and terminates the ones still running.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ProcessInstanceWrapperMutationTests : IDisposable
{
    private const int ExitTimeoutMilliseconds = 10_000;

    private readonly List<Process> _children = [];

    public void Dispose()
    {
        foreach (Process child in _children)
        {
            try
            {
                if (!child.HasExited)
                {
                    child.Kill();
                }
            }
            catch (InvalidOperationException)
            {
                // Released by the wrapper under test: only cmd.exe children are wrapped directly, and they end by themselves.
            }

            child.Dispose();
        }
    }

    [Fact]
    public void Properties_ShouldDescribeARunningProcessWithoutWindow()
    {
        Process child = StartChild("ping.exe", "-n 30 127.0.0.1");

        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        sut.Id.ShouldBe(child.Id);
        sut.ProcessName.ShouldBe(child.ProcessName);
        sut.HasExited.ShouldBeFalse();
        sut.MainWindowHandle.ShouldBe(IntPtr.Zero);
        sut.CloseMainWindow().ShouldBeFalse();
        sut.WaitForExit(0).ShouldBeFalse();
    }

    [Fact]
    public void Kill_ShouldTerminateTheProcess()
    {
        Process child = StartChild("ping.exe", "-n 30 127.0.0.1");
        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        sut.Kill(entireProcessTree: false);

        sut.WaitForExit(ExitTimeoutMilliseconds).ShouldBeTrue();
        sut.HasExited.ShouldBeTrue();
    }

    [Fact]
    public void WaitForExit_ShouldReturnAfterTheProcessHasExited()
    {
        Process child = StartChild("ping.exe", "-n 2 127.0.0.1");
        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        sut.WaitForExit();

        sut.HasExited.ShouldBeTrue();
    }

    [Fact]
    public async Task WaitForExitAsync_ShouldCompleteAfterTheProcessHasExited()
    {
        Process child = StartChild("ping.exe", "-n 2 127.0.0.1");
        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        await sut.WaitForExitAsync();

        sut.HasExited.ShouldBeTrue();
    }

    [Fact]
    public async Task WaitForExitAsync_ShouldCompleteAfterTheProcessHasExited_WhenItCanBeCancelled()
    {
        Process child = StartChild("ping.exe", "-n 2 127.0.0.1");
        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        await sut.WaitForExitAsync(TestContext.Current.CancellationToken);

        sut.HasExited.ShouldBeTrue();
    }

    [Fact]
    public async Task WaitForExitAsync_ShouldStopWaiting_WhenItIsCancelled()
    {
        Process child = StartChild("ping.exe", "-n 30 127.0.0.1");
        using ProcessInstanceWrapper sut = WrapSecondHandle(child);

        await Should.ThrowAsync<OperationCanceledException>(() => sut.WaitForExitAsync(new CancellationToken(canceled: true)));

        sut.HasExited.ShouldBeFalse();
    }

    [Fact]
    public void StandardOutput_ShouldReadWhatTheProcessWrites()
    {
        using ProcessInstanceWrapper sut = new(StartChild("cmd.exe", "/c echo eBRestarter"));

        sut.StandardOutput.ReadToEnd().Trim().ShouldBe("eBRestarter");
    }

    [Fact]
    public void StandardError_ShouldReadTheErrorsOfTheProcess()
    {
        using ProcessInstanceWrapper sut = new(StartChild("cmd.exe", "/c echo eBRestarter 1>&2"));

        sut.StandardError.ReadToEnd().Trim().ShouldBe("eBRestarter");
    }

    [Fact]
    public void Dispose_ShouldReleaseTheProcess()
    {
        Process child = StartChild("ping.exe", "-n 30 127.0.0.1");
        ProcessInstanceWrapper sut = WrapSecondHandle(child);

        sut.Dispose();

        Should.Throw<InvalidOperationException>(() => sut.Id);
    }

    /// <summary>
    /// The wrapper gets its own handle, so the test can still terminate the child after the wrapper released it.
    /// The child is still running and its handle is open, so the id cannot belong to another process.
    /// </summary>
    private static ProcessInstanceWrapper WrapSecondHandle(Process child) => new(Process.GetProcessById(child.Id));

    private Process StartChild(string program, string arguments)
    {
        Process child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program), arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }).ShouldNotBeNull();
        _children.Add(child);

        return child;
    }
}
