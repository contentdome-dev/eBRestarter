using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.ViewModels.Pages;

[Trait("Category", "Mutation")]
public sealed class ViewModelOptionsExtensionMutationTests
{
    private static readonly LanguageOption English = new("English", 1);
    private static readonly LanguageOption German = new("Deutsch", 0);

    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();
    private readonly IInboundPortTabRestarterExtensionService _extension = Substitute.For<IInboundPortTabRestarterExtensionService>();
    private readonly ILocalizationProvider _localization = Substitute.For<ILocalizationProvider>();
    private readonly IUIOptionsProvider _options = Substitute.For<IUIOptionsProvider>();
    private readonly FakeTimeProvider _time = new();

    public ViewModelOptionsExtensionMutationTests()
    {
        _localization.RetrieveString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        SetLanguages(English, German);
    }

    private void SetLanguages(params LanguageOption[] languages)
    {
        _options.GetAvailableLanguages().Returns(new List<LanguageOption>(languages));
    }

    private ViewModelOptionsExtension Create()
    {
        return new(
            _dialogService,
            _extension,
            _localization,
            NullLogger<ViewModelOptionsExtension>.Instance,
            _options,
            _time);
    }

    private ViewModelOptionsExtension CreateSaving()
    {
        _extension.SaveSettings(Arg.Any<TabRestarterLanguage>(), Arg.Any<TimeSpan>())
            .Returns(new TabRestarterSettings(TabRestarterLanguage.German, "https://surf.example/SurfUser", TimeSpan.FromMinutes(5)));
        return Create();
    }

    // The confirmation is hidden after an awaited delay. With this context the continuation runs inside
    // FakeTimeProvider.Advance, so the test can check the state right afterwards.
    private static Task SaveInline(ViewModelOptionsExtension sut)
    {
        using (InlineSynchronizationContext.Install())
        {
            return sut.SaveExtensionConfigCommand.ExecuteAsync(null);
        }
    }

    [Fact]
    public void Constructor_ShouldRequireALanguage()
    {
        SetLanguages();

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => Create());

        exception.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Constructor_ShouldDeployTheExtension_AndKeepTheDefaults_WithoutStoredSettings()
    {
        _extension.LoadSettings().Returns((TabRestarterSettings?)null);

        ViewModelOptionsExtension sut = Create();

        _extension.Received(1).EnsureDeployed();
        sut.ExtensionUrl.ShouldBeEmpty();
        sut.ExtensionSaveStatus.ShouldBeEmpty();
        sut.ExtensionWaitTimeMinutes.ShouldBe(3);
        sut.SelectedExtensionLanguage.ShouldBe(English);
    }

    [Theory]
    [InlineData(TabRestarterLanguage.German, 0)]
    [InlineData(TabRestarterLanguage.English, 1)]
    public void Constructor_ShouldShowTheStoredSettings(TabRestarterLanguage language, int expectedIndex)
    {
        _extension.LoadSettings().Returns(new TabRestarterSettings(language, "https://surf.example/SurfUser", TimeSpan.FromMinutes(5)));

        ViewModelOptionsExtension sut = Create();

        sut.ExtensionUrl.ShouldBe("https://surf.example/SurfUser");
        sut.ExtensionWaitTimeMinutes.ShouldBe(5);
        sut.SelectedExtensionLanguage.Index.ShouldBe(expectedIndex);
    }

    // An older version wrote any number into the config file; the field shows the nearest valid wait time.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(40_000, 35_791)]
    public void Constructor_ShouldShowTheNearestValidWaitTime_WhenTheStoredOneIsOutsideTheLimits(int storedMinutes, int expectedMinutes)
    {
        _extension.LoadSettings().Returns(new TabRestarterSettings(TabRestarterLanguage.German, "https://surf.example/SurfUser", TimeSpan.FromMinutes(storedMinutes)));

        ViewModelOptionsExtension sut = Create();

        sut.ExtensionWaitTimeMinutes.ShouldBe(expectedMinutes);
    }

    [Fact]
    public void ExtensionWaitTimeMinutes_ShouldOfferTheLimitsOfTheWaitTime()
    {
        ViewModelOptionsExtension sut = Create();

        ViewModelOptionsExtension.ExtensionWaitTimeMinutesMin.ShouldBe(TabRestarterSettings.MinimumWaitMinutes);
        ViewModelOptionsExtension.ExtensionWaitTimeMinutesMax.ShouldBe(TabRestarterSettings.MaximumWaitMinutes);
    }

    [Theory]
    [InlineData(0.5, 1)]
    [InlineData(1, 1)]
    [InlineData(2.5, 2.5)]
    [InlineData(35_791, 35_791)]
    [InlineData(35_792, 35_791)]
    [InlineData(double.PositiveInfinity, 35_791)]
    public void ExtensionWaitTimeMinutes_ShouldStayWithinTheLimits(double minutes, double expected)
    {
        ViewModelOptionsExtension sut = Create();
        List<double> notifiedValues = new();
        sut.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ViewModelOptionsExtension.ExtensionWaitTimeMinutes))
            {
                notifiedValues.Add(sut.ExtensionWaitTimeMinutes);
            }
        };

        sut.ExtensionWaitTimeMinutes = minutes;

        sut.ExtensionWaitTimeMinutes.ShouldBe(expected);
        notifiedValues.ShouldNotBeEmpty();
        notifiedValues.ShouldAllBe(value => value == expected);
    }

    [Fact]
    public void ExtensionWaitTimeMinutes_ShouldKeepThePreviousValue_WhenTheNumberBoxIsEmpty()
    {
        ViewModelOptionsExtension sut = Create();
        sut.ExtensionWaitTimeMinutes = 7;

        sut.ExtensionWaitTimeMinutes = double.NaN;

        sut.ExtensionWaitTimeMinutes.ShouldBe(7);
    }

    [Fact]
    public async Task SaveExtensionConfig_ShouldSaveThePreviousWaitTime_WhenTheNumberBoxIsEmpty()
    {
        ViewModelOptionsExtension sut = CreateSaving();
        sut.ExtensionWaitTimeMinutes = 7;
        sut.ExtensionWaitTimeMinutes = double.NaN;

        await sut.SaveExtensionConfigCommand.ExecuteAsync(null);

        _extension.Received(1).SaveSettings(Arg.Any<TabRestarterLanguage>(), TimeSpan.FromMinutes(7));
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public void Constructor_ShouldKeepTheFirstLanguage_WhenTheStoredOneIsNotOffered()
    {
        SetLanguages(German);
        _extension.LoadSettings().Returns(new TabRestarterSettings(TabRestarterLanguage.English, "https://surf.example/SurfUser", TimeSpan.FromMinutes(5)));

        ViewModelOptionsExtension sut = Create();

        sut.SelectedExtensionLanguage.ShouldBe(German);
    }

    [Theory]
    [InlineData(1, TabRestarterLanguage.English)]
    [InlineData(0, TabRestarterLanguage.German)]
    public async Task SaveExtensionConfig_ShouldWriteTheSettingsAndConfirmThem(int languageIndex, TabRestarterLanguage expectedLanguage)
    {
        _extension.SaveSettings(Arg.Any<TabRestarterLanguage>(), Arg.Any<TimeSpan>())
            .Returns(new TabRestarterSettings(expectedLanguage, "https://surf.example/NewUser", TimeSpan.FromMinutes(7)));
        ViewModelOptionsExtension sut = Create();
        sut.SelectedExtensionLanguage = languageIndex == 1 ? English : German;
        sut.ExtensionWaitTimeMinutes = 7;

        await sut.SaveExtensionConfigCommand.ExecuteAsync(null);

        _extension.Received(1).SaveSettings(expectedLanguage, TimeSpan.FromMinutes(7));
        sut.ExtensionUrl.ShouldBe("https://surf.example/NewUser");
        sut.ExtensionSaveStatus.ShouldBe("Options_SavedSuccessfully");
        sut.SaveExtensionConfigCommand.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task SaveExtensionConfig_ShouldHideTheConfirmation_AfterThreeSeconds()
    {
        ViewModelOptionsExtension sut = CreateSaving();
        await SaveInline(sut);

        _time.Advance(TimeSpan.FromMilliseconds(2999));
        sut.ExtensionSaveStatus.ShouldBe("Options_SavedSuccessfully");

        _time.Advance(TimeSpan.FromMilliseconds(1));
        sut.ExtensionSaveStatus.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveExtensionConfig_ShouldKeepTheConfirmationOfASecondSave_ForItsFullDuration()
    {
        ViewModelOptionsExtension sut = CreateSaving();
        await SaveInline(sut);
        _time.Advance(TimeSpan.FromSeconds(2));
        await SaveInline(sut);

        _time.Advance(TimeSpan.FromSeconds(1));
        sut.ExtensionSaveStatus.ShouldBe("Options_SavedSuccessfully");

        _time.Advance(TimeSpan.FromSeconds(2));
        sut.ExtensionSaveStatus.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveExtensionConfig_ShouldShowAnError_WhenTheSettingsCannotBeWritten()
    {
        _extension.SaveSettings(Arg.Any<TabRestarterLanguage>(), Arg.Any<TimeSpan>()).Returns(_ => throw new IOException("read-only"));
        ViewModelOptionsExtension sut = Create();

        await sut.SaveExtensionConfigCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("General_Error", "BrowserExtension_Config_Error_Message", DialogIcon.Error);
        sut.ExtensionSaveStatus.ShouldBeEmpty();
    }

    [Fact]
    public async Task OpenExtensionFolder_ShouldOpenTheFolder()
    {
        ViewModelOptionsExtension sut = Create();

        await sut.OpenExtensionFolderCommand.ExecuteAsync(null);

        _extension.Received(1).OpenExtensionFolder();
        await _dialogService.DidNotReceiveWithAnyArgs().ShowMessageAsync(default!, default!, default);
    }

    [Fact]
    public async Task OpenExtensionFolder_ShouldShowAnError_WhenTheFolderCannotBeOpened()
    {
        _extension.When(extension => extension.OpenExtensionFolder()).Throw(new DirectoryNotFoundException("gone"));
        ViewModelOptionsExtension sut = Create();

        await sut.OpenExtensionFolderCommand.ExecuteAsync(null);

        await _dialogService.Received(1).ShowMessageAsync("Options_ExtensionFolderOpenError_Title", "Options_ExtensionFolderOpenError_Message", DialogIcon.Error);
    }
}
