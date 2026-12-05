using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// Every start goes to a substituted <see cref="IProcessWrapper"/>, so no process is started, closed or shut down.
/// The adapter posts WM_CLOSE to the window handle of a process, so a substituted process either has no window or
/// the handle of a message-only window owned by the test, never a handle that could belong to a real program.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsProcessControlWrapperMutationTests
{
    private readonly FakeLogger<AdapterWindowsProcessControlWrapper> _logger = new();
    private readonly IProcessWrapper _processWrapper = Substitute.For<IProcessWrapper>();

    public static TheoryData<string> IgnoredProcessNames
    {
        get
        {
            using var currentProcess = Process.GetCurrentProcess();

            return new TheoryData<string> { "System", "Idle", "explorer", "EXPLORER", currentProcess.ProcessName.ToUpperInvariant() };
        }
    }

    [Theory]
    [MemberData(nameof(IgnoredProcessNames))]
    public async Task CloseAllOpenProgramsAsync_ShouldOnlyReleaseProtectedProcesses(string processName)
    {
        var process = CreateProcess(processName);
        _processWrapper.GetProcesses().Returns([process]);

        await CreateSut().CloseAllOpenProgramsAsync(1000);

        process.Received(1).Dispose();
        _ = process.DidNotReceive().MainWindowHandle;
        await process.DidNotReceive().WaitForExitAsync();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgramWithoutWindowWithoutWaitingForIt()
    {
        var process = CreateProcess("BackgroundService");
        _processWrapper.GetProcesses().Returns([process]);

        await CreateSut().CloseAllOpenProgramsAsync(1000);

        _ = process.Received().MainWindowHandle;
        process.Received(1).Dispose();
        await process.DidNotReceive().WaitForExitAsync();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgram_WhenItsWindowCannotBeRead()
    {
        var process = Substitute.For<IProcess>();
        process.ProcessName.Returns("Exited");
        process.MainWindowHandle.Returns(_ => throw new InvalidOperationException("exited"));
        _processWrapper.GetProcesses().Returns([process]);

        await CreateSut().CloseAllOpenProgramsAsync(1000);

        process.Received(1).Dispose();
        await process.DidNotReceive().WaitForExitAsync();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldAskAProgramWithWindowToCloseAndWaitForIt()
    {
        using var window = MessageOnlyWindow.Create();
        var process = CreateProcess("Editor");
        process.MainWindowHandle.Returns(window.Handle);
        process.WaitForExitAsync().Returns(Task.CompletedTask);
        _processWrapper.GetProcesses().Returns([process]);

        var closing = CreateSut().CloseAllOpenProgramsAsync(5000);
        bool closeRequested = window.TakeCloseMessage();
        await closing;

        closeRequested.ShouldBeTrue();
        await process.Received(1).WaitForExitAsync();
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgram_WhenItDoesNotCloseInTime()
    {
        var process = CreateProcess("Editor");
        process.WaitForExitAsync().Returns(new TaskCompletionSource().Task);
        _processWrapper.GetProcesses().Returns([process]);
        Task closing;

        // The window is destroyed on the thread that created it, before the wait continues elsewhere.
        using (var window = MessageOnlyWindow.Create())
        {
            process.MainWindowHandle.Returns(window.Handle);
            closing = CreateSut().CloseAllOpenProgramsAsync(1);
            window.TakeCloseMessage().ShouldBeTrue();
        }

        await closing;

        process.Received(1).Dispose();
    }

    [Fact]
    public void OpenDirectoryInFileBrowser_ShouldOpenTheFolderThroughTheShell()
    {
        CreateSut().OpenDirectoryInFileBrowser(@"C:\Some Folder");

        _processWrapper.Received(1).Start(Arg.Is<ProcessStartInfo>(info => info.UseShellExecute && info.Arguments == "\"C:\\Some Folder\""));
    }

    [Fact]
    public void OpenUrlInBrowser_ShouldNotWriteTheEBesucherUsernameToTheLog()
    {
        CreateSut().OpenUrlInBrowser(@"C:\Browser\browser.exe", "--profile \"C:\\Profile\" \"https://www.ebesucher.de/surfbar/SecretSurfer42\"");

        _processWrapper.Received(1).Start(Arg.Any<ProcessStartInfo>());
        _logger.Collector.GetSnapshot().ShouldAllBe(record => !record.Message.Contains("SecretSurfer42", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RunInstaller_ShouldRedirectTheErrorOutputOfMsiexec()
    {
        var process = CreateProcess("msiexec");
        process.StandardOutput.Returns(new StreamReader(new MemoryStream()));
        process.StandardError.Returns(new StreamReader(new MemoryStream()));
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(process);

        CreateSut().RunInstaller(@"C:\Setup\setup.msi");

        _processWrapper.Received(1).Start(Arg.Is<ProcessStartInfo>(info => info.RedirectStandardError && info.RedirectStandardOutput));
    }

    [Fact]
    public void RunInstaller_ShouldLogTheErrorOutputAsWarning_AndTheOutputAsDebug()
    {
        StartInstallerWithOutput(output: "Installation finished.", error: "Error 1603.");

        CreateSut().RunInstaller(@"C:\Setup\setup.msi");

        InstallerOutputEntries().Select(entry => entry.Level).ShouldBe(new[] { LogLevel.Warning, LogLevel.Debug });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RunInstaller_ShouldNotLogEmptyOutput(string emptyOutput)
    {
        StartInstallerWithOutput(output: emptyOutput, error: emptyOutput);

        CreateSut().RunInstaller(@"C:\Setup\setup.msi");

        InstallerOutputEntries().ShouldBeEmpty();
    }

    [Fact]
    public void RunInstaller_ShouldReturn_WhenMsiexecDoesNotStart()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns((IProcess?)null);

        Should.NotThrow(() => CreateSut().RunInstaller(@"C:\Setup\setup.msi"));
    }

    [Fact]
    public void ShutdownComputer_ShouldStartShutdownThroughTheShell()
    {
        CreateSut().ShutdownComputer();

        _processWrapper.Received(1).Start(Arg.Is<ProcessStartInfo>(info =>
            info.UseShellExecute
            && info.Arguments == "/r /f /t 0"
            && info.FileName.EndsWith(@"\shutdown.exe", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ShutdownComputer_ShouldNotThrow_WhenTheStartFails()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Throws(new InvalidOperationException("denied"));

        Should.NotThrow(() => CreateSut().ShutdownComputer());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task StartExecutableAsync_ShouldStartTheFileThroughTheShell_AndReturnTheExitCodeOnceItEnds(int exitCode)
    {
        var process = CreateProcess("setup");
        var exited = new TaskCompletionSource();
        process.WaitForExitAsync().Returns(exited.Task);
        process.ExitCode.Returns(exitCode);
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(process);

        var running = CreateSut().StartExecutableAsync(@"C:\Setup\setup.exe");

        running.IsCompleted.ShouldBeFalse();
        exited.SetResult();
        (await running).ShouldBe(exitCode);
        _processWrapper.Received(1).Start(Arg.Is<ProcessStartInfo>(info => info.FileName == @"C:\Setup\setup.exe" && info.UseShellExecute));
        process.Received(1).Dispose();
    }

    [Fact]
    public async Task StartExecutableAsync_ShouldReturnNoExitCode_WhenTheProcessDoesNotStart()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns((IProcess?)null);

        (await CreateSut().StartExecutableAsync(@"C:\Setup\setup.exe")).ShouldBeNull();
    }

    [Fact]
    public async Task StartExecutableAsync_ShouldNameTheFile_WhenTheStartFails()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Throws(new InvalidOperationException("denied"));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => CreateSut().StartExecutableAsync(@"C:\Setup\setup.exe"));

        exception.Message.ShouldContain(@"C:\Setup\setup.exe");
        exception.InnerException.ShouldNotBeNull().Message.ShouldBe("denied");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenDirectoryInFileBrowser_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().OpenDirectoryInFileBrowser(path!));
        _processWrapper.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenUrlInBrowser_ShouldThrowArgumentException_WhenTheExecutableIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().OpenUrlInBrowser(path!, "https://example.com"));
        _processWrapper.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RunInstaller_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().RunInstaller(path!));
        _processWrapper.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void StartExecutable_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().StartExecutable(path!));
        _processWrapper.DidNotReceiveWithAnyArgs().Start(default!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void StartExecutableAsync_ShouldThrowArgumentException_WhenThePathIsMissing(string? path)
    {
        Should.Throw<ArgumentException>(() => CreateSut().StartExecutableAsync(path!));
        _processWrapper.DidNotReceiveWithAnyArgs().Start(default!);
    }

    private static IProcess CreateProcess(string name)
    {
        var process = Substitute.For<IProcess>();
        process.ProcessName.Returns(name);
        process.MainWindowHandle.Returns(IntPtr.Zero);

        return process;
    }

    private AdapterWindowsProcessControlWrapper CreateSut() => new(_logger, _processWrapper);

    private void StartInstallerWithOutput(string output, string error)
    {
        var process = CreateProcess("msiexec");
        process.StandardOutput.Returns(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(output))));
        process.StandardError.Returns(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(error))));
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(process);
    }

    private IEnumerable<FakeLogRecord> InstallerOutputEntries() =>
        _logger.Collector.GetSnapshot().Where(entry => entry.Id.Id == LogEventIds.OperatingSystem.InstallerOutputReceived);
}
