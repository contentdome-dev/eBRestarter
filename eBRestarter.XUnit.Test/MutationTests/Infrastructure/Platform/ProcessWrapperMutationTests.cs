using System.Diagnostics;
using Shouldly;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Starts only console programs of Windows itself without a window: cmd.exe, which ends by itself, and ping.exe against
/// localhost, which the test terminates. Every other process is only read.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class ProcessWrapperMutationTests : IDisposable
{
    private readonly List<Process> _children = [];
    private readonly ProcessWrapper _sut = new();

    public void Dispose()
    {
        foreach (Process child in _children)
        {
            if (!child.HasExited)
            {
                child.Kill();
            }

            child.Dispose();
        }
    }

    [Fact]
    public void Start_ShouldStartTheProcess()
    {
        ProcessStartInfo startInfo = HiddenConsole("cmd.exe", "/c echo eBRestarter");

        using IProcess process = _sut.Start(startInfo).ShouldNotBeNull();

        process.StandardOutput.ReadToEnd().Trim().ShouldBe("eBRestarter");
        process.WaitForExit();
    }

    [Fact]
    public void Start_ShouldThrowArgumentNullException_WhenTheStartInfoIsMissing()
    {
        Should.Throw<ArgumentNullException>(() => _sut.Start(null!)).ParamName.ShouldBe("processStartInfo");
    }

    [Fact]
    public void GetProcesses_ShouldContainTheTestProcess()
    {
        IProcess[] processes = _sut.GetProcesses();

        try
        {
            processes.Select(process => process.Id).ShouldContain(Environment.ProcessId);
        }
        finally
        {
            DisposeAll(processes);
        }
    }

    [Fact]
    public void GetProcessesByName_ShouldFindAProcessThatTheTestStarted()
    {
        Process child = StartPing();

        IProcess[] processes = _sut.GetProcessesByName(child.ProcessName);

        try
        {
            processes.Select(process => process.Id).ShouldContain(child.Id);
        }
        finally
        {
            DisposeAll(processes);
        }
    }

    [Fact]
    public void GetProcessesByName_ShouldFindNothing_WhenNoProcessHasTheName()
    {
        _sut.GetProcessesByName($"eB_NoSuchProcess_{Guid.NewGuid():N}").ShouldBeEmpty();
    }

    [Fact]
    public void GetProcessById_ShouldReturnTheProcess()
    {
        Process child = StartPing();

        using IProcess process = _sut.GetProcessById(child.Id);

        process.Id.ShouldBe(child.Id);
        process.ProcessName.ShouldBe(child.ProcessName);
    }

    [Fact]
    public void GetProcessById_ShouldThrowArgumentException_WhenNoSuchProcessRuns()
    {
        // Process ids are multiples of four, so this id never belongs to a running process.
        Should.Throw<ArgumentException>(() => _sut.GetProcessById(int.MaxValue));
    }

    private static ProcessStartInfo HiddenConsole(string program, string arguments)
    {
        return new(Path.Combine(Environment.SystemDirectory, program), arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
    }

    private static void DisposeAll(IProcess[] processes)
    {
        foreach (IProcess process in processes)
        {
            process.Dispose();
        }
    }

    private Process StartPing()
    {
        Process child = Process.Start(HiddenConsole("ping.exe", "-n 30 127.0.0.1")).ShouldNotBeNull();
        _children.Add(child);

        return child;
    }
}
