using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.XUnit.Test.Shared.TestDoubles;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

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
            using Process currentProcess = Process.GetCurrentProcess();

            return new TheoryData<string> { "System", "Idle", "explorer", "EXPLORER", currentProcess.ProcessName.ToUpperInvariant() };
        }
    }

    [Theory]
    [MemberData(nameof(IgnoredProcessNames))]
    public async Task CloseAllOpenProgramsAsync_ShouldOnlyReleaseProtectedProcesses(string processName)
    {
        IProcess process = CreateProcess(processName);
        _processWrapper.GetProcesses().Returns([process]);

        await CreateSut().CloseAllOpenProgramsAsync(1000);

        process.Received(1).Dispose();
        _ = process.DidNotReceive().MainWindowHandle;
        await process.DidNotReceive().WaitForExitAsync();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgramWithoutWindowWithoutWaitingForIt()
    {
        IProcess process = CreateProcess("BackgroundService");
        _processWrapper.GetProcesses().Returns([process]);

        await CreateSut().CloseAllOpenProgramsAsync(1000);

        _ = process.Received().MainWindowHandle;
        process.Received(1).Dispose();
        await process.DidNotReceive().WaitForExitAsync();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgram_WhenItsWindowCannotBeRead()
    {
        IProcess process = Substitute.For<IProcess>();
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
        using MessageOnlyWindow window = MessageOnlyWindow.Create();
        IProcess process = CreateProcess("Editor");
        process.MainWindowHandle.Returns(window.Handle);
        process.WaitForExitAsync().Returns(Task.CompletedTask);
        _processWrapper.GetProcesses().Returns([process]);

        Task closing = CreateSut().CloseAllOpenProgramsAsync(5000);
        bool closeRequested = window.TakeCloseMessage();
        await closing;

        closeRequested.ShouldBeTrue();
        await process.Received(1).WaitForExitAsync();
        process.Received(1).Dispose();
    }

    public static TheoryData<Exception> WaitFailures => new()
    {
        new Win32Exception(5),
        new InvalidOperationException("No process is associated with this object."),
        new NotSupportedException("remote"),
    };

    [Theory]
    [MemberData(nameof(WaitFailures))]
    public async Task CloseAllOpenProgramsAsync_ShouldSkipAProgramThatCannotBeWaitedFor_AndStillWaitForTheOthers(Exception failure)
    {
        using MessageOnlyWindow window = MessageOnlyWindow.Create();
        IProcess elevated = CreateProcess("Taskmgr");
        elevated.MainWindowHandle.Returns(window.Handle);
        elevated.WaitForExitAsync().Returns(Task.FromException(failure));
        IProcess editor = CreateProcess("Editor");
        editor.MainWindowHandle.Returns(window.Handle);
        TaskCompletionSource editorExited = new();
        editor.WaitForExitAsync().Returns(editorExited.Task);
        _processWrapper.GetProcesses().Returns([elevated, editor]);

        Task closing = CreateSut().CloseAllOpenProgramsAsync(5000);
        bool finishedBeforeTheEditorClosed = closing.IsCompleted;
        editorExited.SetResult();
        await closing;
        while (window.TakeCloseMessage())
        {
        }

        finishedBeforeTheEditorClosed.ShouldBeFalse();
        elevated.Received(1).Dispose();
        editor.Received(1).Dispose();
        FakeLogRecord warning = _logger.Collector.GetSnapshot().Where(entry => entry.Level >= LogLevel.Warning).ShouldHaveSingleItem();
        warning.Id.Id.ShouldBe(LogEventIds.OperatingSystem.ProcessExitWaitFailed);
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.Message.ShouldContain("Taskmgr");
        warning.Exception.ShouldBeSameAs(failure);
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldFail_WhenWaitingFailsUnexpectedly()
    {
        using MessageOnlyWindow window = MessageOnlyWindow.Create();
        IProcess process = CreateProcess("Editor");
        process.MainWindowHandle.Returns(window.Handle);
        process.WaitForExitAsync().Returns(Task.FromException(new FormatException("bug")));
        _processWrapper.GetProcesses().Returns([process]);

        await Should.ThrowAsync<FormatException>(() => CreateSut().CloseAllOpenProgramsAsync(5000));
        window.TakeCloseMessage();

        process.Received(1).Dispose();
    }

    [Fact]
    public async Task CloseAllOpenProgramsAsync_ShouldReleaseAProgram_WhenItDoesNotCloseInTime()
    {
        IProcess process = CreateProcess("Editor");
        process.WaitForExitAsync().Returns(new TaskCompletionSource().Task);
        _processWrapper.GetProcesses().Returns([process]);
        Task closing;

        // The window is destroyed on the thread that created it, before the wait continues elsewhere.
        using (MessageOnlyWindow window = MessageOnlyWindow.Create())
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
        IProcess process = CreateProcess("msiexec");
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
    public void ShutdownComputer_ShouldStartShutdownThroughTheShell_AndReportTheAcceptedRestart()
    {
        IProcess shutdown = CreateProcess("shutdown");
        shutdown.WaitForExit(10000).Returns(true);
        shutdown.ExitCode.Returns(0);
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(shutdown);

        CreateSut().ShutdownComputer().ShouldBeTrue();

        _processWrapper.Received(1).Start(Arg.Is<ProcessStartInfo>(info =>
            info.UseShellExecute
            && info.Arguments == "/r /f /t 0"
            && info.FileName.EndsWith(@"\shutdown.exe", StringComparison.OrdinalIgnoreCase)));
        shutdown.Received(1).Dispose();
        _logger.Collector.GetSnapshot().ShouldNotContain(entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(1190)]
    [InlineData(5)]
    public void ShutdownComputer_ShouldReportARefusedRestart_WithTheExitCode(int exitCode)
    {
        IProcess shutdown = CreateProcess("shutdown");
        shutdown.WaitForExit(10000).Returns(true);
        shutdown.ExitCode.Returns(exitCode);
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(shutdown);

        CreateSut().ShutdownComputer().ShouldBeFalse();

        FakeLogRecord error = _logger.Collector.GetSnapshot().Where(entry => entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        error.Id.Id.ShouldBe(LogEventIds.OperatingSystem.ProcessShutdownFailed);
        error.Message.ShouldContain(exitCode.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ShutdownComputer_ShouldReportARefusedRestart_WhenShutdownDoesNotEndInTime()
    {
        IProcess shutdown = CreateProcess("shutdown");
        shutdown.WaitForExit(10000).Returns(false);
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(shutdown);

        CreateSut().ShutdownComputer().ShouldBeFalse();

        _ = shutdown.DidNotReceive().ExitCode;
        _logger.Collector.GetSnapshot().ShouldContain(entry => entry.Level == LogLevel.Error && entry.Id.Id == LogEventIds.OperatingSystem.ProcessShutdownFailed);
    }

    [Fact]
    public void ShutdownComputer_ShouldReportARefusedRestart_WhenNoProcessStarts()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns((IProcess?)null);

        CreateSut().ShutdownComputer().ShouldBeFalse();
    }

    [Fact]
    public void ShutdownComputer_ShouldReportARefusedRestart_WhenTheStartFails()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Throws(new InvalidOperationException("denied"));

        CreateSut().ShutdownComputer().ShouldBeFalse();
    }

    [Fact]
    public void OpenUrlInBrowser_ShouldReportTheStart()
    {
        CreateSut().OpenUrlInBrowser(@"C:\Browser\browser.exe", "https://example.com").ShouldBeTrue();
    }

    [Fact]
    public void OpenUrlInBrowser_ShouldReportAFailedStart()
    {
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Throws(new Win32Exception(1260));

        CreateSut().OpenUrlInBrowser(@"C:\Browser\browser.exe", "https://example.com").ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task StartExecutableAsync_ShouldStartTheFileThroughTheShell_AndReturnTheExitCodeOnceItEnds(int exitCode)
    {
        IProcess process = CreateProcess("setup");
        TaskCompletionSource exited = new();
        process.WaitForExitAsync().Returns(exited.Task);
        process.ExitCode.Returns(exitCode);
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(process);

        Task<int?> running = CreateSut().StartExecutableAsync(@"C:\Setup\setup.exe");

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

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(() => CreateSut().StartExecutableAsync(@"C:\Setup\setup.exe"));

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
        IProcess process = Substitute.For<IProcess>();
        process.ProcessName.Returns(name);
        process.MainWindowHandle.Returns(IntPtr.Zero);

        return process;
    }

    private AdapterWindowsProcessControlWrapper CreateSut() => new(_logger, _processWrapper);

    private void StartInstallerWithOutput(string output, string error)
    {
        IProcess process = CreateProcess("msiexec");
        process.StandardOutput.Returns(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(output))));
        process.StandardError.Returns(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(error))));
        _processWrapper.Start(Arg.Any<ProcessStartInfo>()).Returns(process);
    }

    private IEnumerable<FakeLogRecord> InstallerOutputEntries()
    {
        return _logger.Collector.GetSnapshot().Where(entry => entry.Id.Id == LogEventIds.OperatingSystem.InstallerOutputReceived);
    }
}
