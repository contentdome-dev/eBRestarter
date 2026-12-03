using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Dialogs;

[Trait("Category", "Mutation")]
public sealed class ViewModelActivateApiMutationTests
{
    private const string ErrorColor = "#E40E87";
    private const string SuccessColor = "#7ED422";

    // The dialog does not touch the file system; the account service that reads the file is a substitute.
    private const string ExistingFile = @"C:\Legacy\eBRestarter.dat";

    private readonly IInboundPortEVisitorAccountService _accountService = Substitute.For<IInboundPortEVisitorAccountService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();

    public ViewModelActivateApiMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
    }

    private ViewModelActivateApi Create() => new(_accountService, _localization, NullLogger<ViewModelActivateApi>.Instance);

    [Fact]
    public void Constructor_ShouldPrefillTheStoredCredentials()
    {
        _accountService.Credentials.Returns(new ApiCredentials("SurfUser", "secret-key"));

        var sut = Create();

        sut.Username.ShouldBe("SurfUser");
        sut.ApiKey.ShouldBe("secret-key");
        sut.StatusMessage.ShouldBeEmpty();
        sut.StatusColor.ShouldBe("Transparent");
    }

    [Fact]
    public void Constructor_ShouldLeaveTheInputsEmpty_WithoutStoredCredentials()
    {
        _accountService.Credentials.Returns((ApiCredentials?)null);

        var sut = Create();

        sut.Username.ShouldBeEmpty();
        sut.ApiKey.ShouldBeEmpty();
        sut.SubmitCommand.CanExecute(null).ShouldBeFalse();
    }

    [Theory]
    [InlineData("SurfUser", "secret-key", true)]
    [InlineData("", "secret-key", false)]
    [InlineData("   ", "secret-key", false)]
    [InlineData("SurfUser", "", false)]
    [InlineData("SurfUser", "   ", false)]
    public void Submit_ShouldRequireUsernameAndApiKey(string username, string apiKey, bool expectedCanSubmit)
    {
        var sut = Create();

        sut.Username = username;
        sut.ApiKey = apiKey;

        sut.SubmitCommand.CanExecute(null).ShouldBe(expectedCanSubmit);
    }

    [Theory]
    [InlineData(ApiCredentialsCheck.Valid, "ActivateApi_Success", SuccessColor)]
    [InlineData(ApiCredentialsCheck.InvalidCredentials, "ActivateApi_InvalidCredentials", ErrorColor)]
    [InlineData(ApiCredentialsCheck.ConnectionFailed, "ActivateApi_ConnectionFailed", ErrorColor)]
    public async Task Submit_ShouldShowTheResultOfTheCheck(ApiCredentialsCheck check, string expectedMessage, string expectedColor)
    {
        _accountService.ActivateAsync("SurfUser", "secret-key").Returns(check);
        var sut = Create();
        sut.Username = "SurfUser";
        sut.ApiKey = "secret-key";

        await sut.SubmitCommand.ExecuteAsync(null);

        sut.StatusMessage.ShouldBe(expectedMessage);
        sut.StatusColor.ShouldBe(expectedColor);
        sut.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task Submit_ShouldReportASaveError_WhenTheCredentialsCannotBeStored()
    {
        _accountService.ActivateAsync(Arg.Any<string>(), Arg.Any<string>()).ThrowsAsync(new InvalidOperationException("encryption failed"));
        var sut = Create();
        sut.Username = "SurfUser";
        sut.ApiKey = "secret-key";

        await sut.SubmitCommand.ExecuteAsync(null);

        sut.StatusMessage.ShouldBe("ActivateApi_SaveError");
        sut.StatusColor.ShouldBe(ErrorColor);
        sut.IsBusy.ShouldBeFalse();
        sut.SubmitCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task Submit_ShouldShowTheCheckAndBlockResubmitting_WhileTheCheckRuns()
    {
        var pendingCheck = new TaskCompletionSource<ApiCredentialsCheck>();
        _accountService.ActivateAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(pendingCheck.Task);
        var sut = Create();
        sut.Username = "SurfUser";
        sut.ApiKey = "secret-key";

        var running = sut.SubmitCommand.ExecuteAsync(null);

        sut.IsBusy.ShouldBeTrue();
        sut.StatusMessage.ShouldBe("ActivateApi_Checking");
        sut.SubmitCommand.CanExecute(null).ShouldBeFalse();

        pendingCheck.SetResult(ApiCredentialsCheck.Valid);
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        sut.IsBusy.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ImportLegacyFile_ShouldReportAMissingFile_WithoutReadingIt_WhenNoPathIsGiven(string filePath)
    {
        var sut = Create();

        sut.ImportLegacyFile(filePath);

        sut.StatusMessage.ShouldBe("ActivateApi_FileNotFound");
        sut.StatusColor.ShouldBe(ErrorColor);
        _accountService.DidNotReceiveWithAnyArgs().ReadLegacyCredentialsFile(default!);
    }

    public static TheoryData<Exception> MissingFileFailures() => new()
    {
        new FileNotFoundException("missing", ExistingFile),
        new DirectoryNotFoundException("missing folder"),
    };

    [Theory]
    [MemberData(nameof(MissingFileFailures))]
    public void ImportLegacyFile_ShouldReportAMissingFile_WhenTheServiceCannotFindIt(Exception failure)
    {
        _accountService.ReadLegacyCredentialsFile(ExistingFile).Throws(failure);
        var sut = Create();
        sut.Username = "SurfUser";

        sut.ImportLegacyFile(ExistingFile);

        sut.StatusMessage.ShouldBe("ActivateApi_FileNotFound");
        sut.StatusColor.ShouldBe(ErrorColor);
        sut.Username.ShouldBe("SurfUser");
    }

    [Fact]
    public void ImportLegacyFile_ShouldFillInTheImportedCredentials()
    {
        _accountService.ReadLegacyCredentialsFile(ExistingFile).Returns(new ApiCredentials("LegacyUser", "legacy-key"));
        var sut = Create();

        sut.ImportLegacyFile(ExistingFile);

        sut.Username.ShouldBe("LegacyUser");
        sut.ApiKey.ShouldBe("legacy-key");
        sut.StatusMessage.ShouldBe("ActivateApi_ImportSuccess");
        sut.StatusColor.ShouldBe("{ThemeResource SystemFillColorSuccessBrush}");
    }

    public static TheoryData<Exception> ReadFailures() => new()
    {
        new IOException("unexpected format"),
        new UnauthorizedAccessException("access denied"),
    };

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public void ImportLegacyFile_ShouldClearTheInputsAndReportAnError_WhenTheFileCannotBeRead(Exception failure)
    {
        _accountService.ReadLegacyCredentialsFile(ExistingFile).Throws(failure);
        var sut = Create();
        sut.Username = "SurfUser";
        sut.ApiKey = "secret-key";

        sut.ImportLegacyFile(ExistingFile);

        sut.Username.ShouldBeEmpty();
        sut.ApiKey.ShouldBeEmpty();
        sut.StatusMessage.ShouldBe("ActivateApi_ImportError");
        sut.StatusColor.ShouldBe(ErrorColor);
    }

    [Fact]
    public void ImportLegacyFile_ShouldNotHideUnexpectedErrors()
    {
        _accountService.ReadLegacyCredentialsFile(ExistingFile).Throws(new InvalidOperationException("bug"));
        var sut = Create();

        Should.Throw<InvalidOperationException>(() => sut.ImportLegacyFile(ExistingFile));
    }
}
