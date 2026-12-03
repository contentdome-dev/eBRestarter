using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Browsers.UseCases;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Platform.Ports.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Browsers;

/// <summary>
/// Download, file system, process control and signature check are substitutes, so nothing is downloaded,
/// deleted or executed.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class DownloadBrowserUseCaseMutationTests
{
    private const string DownloadsFolder = @"C:\Users\Test\Downloads";
    private const string DownloadUrl = "https://download.example.test/firefox";
    private const string InstallerPath = @"C:\Users\Test\Downloads\Firefox_Installer.exe";

    private readonly IOutboundPortHttpDownload _download = Substitute.For<IOutboundPortHttpDownload>();
    private readonly IOutboundPortFileSystem _fileSystem = Substitute.For<IOutboundPortFileSystem>();
    private readonly IOutboundPortOsAppPathProvider _pathProvider = Substitute.For<IOutboundPortOsAppPathProvider>();
    private readonly IOutboundPortOsProcessControl _processControl = Substitute.For<IOutboundPortOsProcessControl>();
    private readonly IOutboundPortExecutableSignatureVerifier _signatureVerifier = Substitute.For<IOutboundPortExecutableSignatureVerifier>();
    private readonly IProgress<DownloadProgressStatus> _progress = Substitute.For<IProgress<DownloadProgressStatus>>();
    private readonly DownloadBrowserUseCase _sut;

    public DownloadBrowserUseCaseMutationTests()
    {
        _pathProvider.RetrieveDownloadsPath().Returns(DownloadsFolder);
        _fileSystem.CombinePaths(Arg.Any<string[]>()).Returns(call => string.Join('\\', call.Arg<string[]>()));

        _sut = new DownloadBrowserUseCase(
            _download,
            _fileSystem,
            Substitute.For<IOutboundPortApplicationLogger<DownloadBrowserUseCase>>(),
            _pathProvider,
            _processControl,
            _signatureVerifier);
    }

    [Fact]
    public async Task DownloadInstallerAsync_ShouldDownloadIntoTheDownloadsFolderAndReturnThePath()
    {
        var path = await _sut.DownloadInstallerAsync("Firefox", DownloadUrl, _progress, CancellationToken.None);

        path.ShouldBe(InstallerPath);
        await _download.Received(1).DownloadFileAsync(DownloadUrl, InstallerPath, _progress, CancellationToken.None);
    }

    [Theory]
    [InlineData("", DownloadUrl)]
    [InlineData("  ", DownloadUrl)]
    [InlineData("Firefox", "")]
    [InlineData("Firefox", "  ")]
    public void DownloadInstallerAsync_ShouldRejectMissingValuesWithoutDownloading(string browserName, string downloadUrl)
    {
        Should.Throw<ArgumentException>(() => _sut.DownloadInstallerAsync(browserName, downloadUrl, _progress, CancellationToken.None));

        _download.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void DownloadInstallerAsync_ShouldRejectAMissingProgressWithoutDownloading()
    {
        Should.Throw<ArgumentNullException>(() => _sut.DownloadInstallerAsync("Firefox", DownloadUrl, null!, CancellationToken.None));

        _download.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task StartInstallerAsync_ShouldStartATrustedInstaller()
    {
        _signatureVerifier.IsTrustedPublisher(InstallerPath).Returns(true);

        await _sut.StartInstallerAsync(InstallerPath);

        await _processControl.Received(1).StartExecutableAsync(InstallerPath);
        _fileSystem.DidNotReceiveWithAnyArgs().DeleteFile(default!);
    }

    [Fact]
    public async Task StartInstallerAsync_ShouldDeleteAnUntrustedInstallerInsteadOfStartingIt()
    {
        _signatureVerifier.IsTrustedPublisher(InstallerPath).Returns(false);

        await Should.ThrowAsync<InvalidOperationException>(() => _sut.StartInstallerAsync(InstallerPath));

        _fileSystem.Received(1).DeleteFile(InstallerPath);
        _processControl.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void StartInstallerAsync_ShouldRejectAMissingPathWithoutStartingAnything(string installerPath)
    {
        Should.Throw<ArgumentException>(() => _sut.StartInstallerAsync(installerPath));

        _signatureVerifier.ReceivedCalls().ShouldBeEmpty();
        _processControl.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void CleanupPartialDownload_ShouldDeleteTheInstaller_OnlyWhenItExists(bool exists, int expectedDeletes)
    {
        _fileSystem.FileExists(InstallerPath).Returns(exists);

        _sut.CleanupPartialDownload("Firefox");

        _fileSystem.Received(expectedDeletes).DeleteFile(InstallerPath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void CleanupPartialDownload_ShouldRejectAMissingBrowserNameWithoutTouchingFiles(string browserName)
    {
        Should.Throw<ArgumentException>(() => _sut.CleanupPartialDownload(browserName));

        _fileSystem.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(nameof(IOException))]
    [InlineData(nameof(UnauthorizedAccessException))]
    [InlineData(nameof(ObjectDisposedException))]
    public void CleanupPartialDownload_ShouldIgnoreFileErrors(string errorType)
    {
        Exception error = errorType switch
        {
            nameof(IOException) => new IOException("The file is in use."),
            nameof(UnauthorizedAccessException) => new UnauthorizedAccessException("Access denied."),
            _ => new ObjectDisposedException("stream"),
        };
        _fileSystem.FileExists(InstallerPath).Returns(true);
        _fileSystem.When(fileSystem => fileSystem.DeleteFile(InstallerPath)).Throw(error);

        Should.NotThrow(() => _sut.CleanupPartialDownload("Firefox"));
    }

    [Fact]
    public void CleanupPartialDownload_ShouldPassOnOtherErrors()
    {
        _fileSystem.FileExists(InstallerPath).Returns(true);
        _fileSystem.When(fileSystem => fileSystem.DeleteFile(InstallerPath)).Throw(new InvalidOperationException("Unexpected."));

        Should.Throw<InvalidOperationException>(() => _sut.CleanupPartialDownload("Firefox"));
    }
}
