using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eBRestarter.Application.Api.ObjectArchetypes.DTOs;
using eBRestarter.Application.Api.Ports.Inbound;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.Globalization;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

/// <summary>
/// Overview page: earnings chart and IP information from the eBesucher API.
/// </summary>
public sealed partial class ViewModelGeneralOverview : ObservableObject, IDisposable
{
    private const double AxisTextSize = 12;
    private const double ChartValueChangeEpsilon = 0.0001;

    // Widths in effective pixels; the character width is relative to the text size.
    private const double XAxisCharacterWidth = 0.55;
    private const double XAxisLabelGap = 2;
    private const double XAxisMinimumTextSize = 10;
    private const double YAxisAreaWidth = 110;

    private const int ColumnSeriesCornerRadius = 5;
    private const int DaysPerMonthLabelCount = 31;
    private const int EarningsRefreshTriggerMinute = 5;
    private const int HourLabelLength = 2;
    private const int InitialHourlyChartSlotCount = 24;
    private const int XAxisStep = 1;
    // Whole points. A larger minimum hid every label but 0 when all hourly values stayed below it.
    private const int YAxisMinStep = 1;
    // The short date of the language: "05.12.2026" in German, "12/5/2026" in English.
    private const string DateFormatShortDate = "d";
    private const string DateFormatMonthFull = "MMMM";
    private const string DateFormatTimeHourMinute = "HH:mm";
    private const string DateFormatYearFull = "yyyy";
    private const string DefaultPlaceholderDash = "-";
    private const string EarningsNumberFormat = "{0:N0}";
    private const string RouteNameOptions = "Options";
    private const string KeyApiIsNotEnabled = "API_isNotEnabled";
    private const string KeyChartFakeDataMode = "Chart_FakeDataMode";
    private const string KeyChartMonthsShort = "Chart_MonthsShort";
    private const string KeyChartSeriesEarnings = "Chart_SeriesEarnings";
    private const string KeyChartTitleDaily = "Chart_TitleDaily";
    private const string KeyChartTitleHourly = "Chart_TitleHourly";
    private const string KeyChartTitleOverview = "Chart_TitleOverview";
    private const string KeyChartTitleYearly = "Chart_TitleYearly";
    private const string KeyChartXAxisDay = "Chart_XAxisDay";
    private const string KeyChartXAxisMonth = "Chart_XAxisMonth";
    private const string KeyChartXAxisTime = "Chart_XAxisTime";
    private const string KeyChartYAxisPoints = "Chart_YAxisPoints";
    private const string KeyEarningsLoadFailed = "General_EarningsLoadFailed";
    private const string KeyGeneralNextRefresh = "General_NextRefresh";
    private const string KeyGeneralToday = "General_Today";

    private static readonly TimeSpan TimerTickInterval = TimeSpan.FromSeconds(1);

    private readonly IInboundPortEVisitorAccountService _accountService;
    private readonly ILocalizationProvider _localization;
    private readonly ILogger<ViewModelGeneralOverview> _logger;
    private readonly INavigationService _navigationService;
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IUiTimer _timer;

    private readonly ObservableCollection<ObservableValue> _chartValues;
    private readonly ICartesianAxis[][] _xAxesByPivotIndex;

    private volatile bool _disposed;
    private bool _isApiConfigured;
    private (string Username, string ApiKey) _apiCredentials;
    private EarningsData? _cachedEarnings;
    private DateTime _lastRefreshDate;
    private DateTime _nextRefreshDue;

    public ViewModelGeneralOverview(
        IInboundPortEVisitorAccountService accountService,
        ILocalizationProvider localization,
        ILogger<ViewModelGeneralOverview> logger,
        INavigationService navigationService,
        IInboundPortSettingsStore settingsStore,
        TimeProvider timeProvider,
        IUiDispatcher uiDispatcher)
    {
        _accountService = accountService;
        _localization = localization;
        _logger = logger;
        _navigationService = navigationService;
        _settingsStore = settingsStore;
        _timeProvider = timeProvider;
        _uiDispatcher = uiDispatcher;

        _isApiConfigured = _accountService.Credentials is not null;
        _apiCredentials = CredentialsOf(_settingsStore.Current.Settings);

        DateTime now = Now;

        _lastRefreshDate = now.Date;
        _nextRefreshDue = NextRefreshAfter(now);
        CurrentDay = _localization.RetrieveString(KeyGeneralToday);
        CurrentMonth = now.ToString(DateFormatMonthFull, CultureInfo.CurrentCulture);
        CurrentYear = now.ToString(DateFormatYearFull, CultureInfo.CurrentCulture);

        YAxes =
        [
            new Axis
            {
                Name = _localization.RetrieveString(KeyChartYAxisPoints),
                NameTextSize = AxisTextSize,
                LabelsDensity = 1,
                MinStep = YAxisMinStep,
                MinLimit = 0,
                TextSize = AxisTextSize
            }
        ];

        _chartValues = [];

        for (int index = 0; index < InitialHourlyChartSlotCount; index++)
        {
            _chartValues.Add(new ObservableValue(0));
        }

        Series =
        [
            new ColumnSeries<ObservableValue>
            {
                Values = _chartValues,
                Name = _localization.RetrieveString(KeyChartSeriesEarnings),
                Rx = ColumnSeriesCornerRadius,
                Ry = ColumnSeriesCornerRadius
            }
        ];

        _xAxesByPivotIndex = BuildXAxesForAllPivots();

        _settingsStore.Changed += OnSettingsChanged;

        _timer = _uiDispatcher.CreateTimer(TimerTickInterval);

        _timer.Tick += OnTimerTick;

        _timer.Start();

        Task.Run(LoadDataAsync);
    }

    public string ChartTitle
    {
        get
        {
            if (_isApiConfigured is false && UseScreenshotFakeData is false)
            {
                return _localization.RetrieveString(KeyApiIsNotEnabled);
            }

            DateTime now = Now;
            string title = SelectedPivotIndex switch
            {
                0 => string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyChartTitleHourly), now.ToString(DateFormatShortDate, CultureInfo.CurrentCulture)),
                1 => string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyChartTitleDaily), now.ToString(DateFormatMonthFull, CultureInfo.CurrentCulture)),
                2 => string.Format(CultureInfo.CurrentCulture, _localization.RetrieveString(KeyChartTitleYearly), now.ToString(DateFormatYearFull, CultureInfo.CurrentCulture)),
                _ => _localization.RetrieveString(KeyChartTitleOverview)
            };

            if (UseScreenshotFakeData)
            {
                title += _localization.RetrieveString(KeyChartFakeDataMode);
            }

            return title;
        }
    }

    /// <summary>
    /// Time of the next earnings refresh; empty while the API is not configured.
    /// </summary>
    [ObservableProperty] public partial string ClockNextEarningsRefresh { get; set; } = string.Empty;
    [ObservableProperty] public partial string CountryCode { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string CountryName { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string CurrentDay { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string CurrentMonth { get; set; }
    [ObservableProperty] public partial string CurrentYear { get; set; }
    [ObservableProperty] public partial string EarningsThisDaySum { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string EarningsThisMonthSum { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string EarningsThisYearSum { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string Host { get; set; } = DefaultPlaceholderDash;
    [ObservableProperty] public partial string IpAddress { get; set; } = DefaultPlaceholderDash;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(XAxes))]
    [NotifyPropertyChangedFor(nameof(ChartTitle))]
    public partial int SelectedPivotIndex { get; set; }

    [ObservableProperty] public partial ObservableCollection<ISeries> Series { get; set; }

    public bool UseScreenshotFakeData { get; set; }

    public IEnumerable<ICartesianAxis> XAxes
    {
        get { return _xAxesByPivotIndex[Math.Clamp(SelectedPivotIndex, 0, _xAxesByPivotIndex.Length - 1)]; }
    }

    public IEnumerable<ICartesianAxis> YAxes { get; }

    private DateTime Now
    {
        get { return _timeProvider.GetLocalNow().DateTime; }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _settingsStore.Changed -= OnSettingsChanged;
    }

    /// <summary>
    /// Colors the chart for the current theme; the view calls it when it loads and after every theme change.
    /// </summary>
    public void ApplyChartPalette(ChartPalette palette)
    {
        foreach (ColumnSeries<ObservableValue> series in Series.OfType<ColumnSeries<ObservableValue>>())
        {
            series.Fill = new SolidColorPaint(new SKColor(palette.SeriesColor));
        }

        foreach (Axis axis in YAxes.OfType<Axis>())
        {
            axis.SeparatorsPaint = new SolidColorPaint(new SKColor(palette.SeparatorColor)) { StrokeThickness = 1 };

            ApplyAxisLabelColor(axis, palette.LabelColor);
        }

        foreach (Axis axis in GetAllXAxes())
        {
            ApplyAxisLabelColor(axis, palette.LabelColor);
        }
    }

    /// <summary>
    /// Labels every column of the x-axes. In a narrow chart, the text shrinks first; once it would become too small,
    /// the chart leaves out labels on its own. The view calls it whenever the width of the chart changes.
    /// </summary>
    public void FitXAxisLabels(double chartWidth)
    {
        foreach (Axis axis in GetAllXAxes())
        {
            int columnCount = InitialHourlyChartSlotCount;
            int longestLabel = HourLabelLength;

            if (axis.Labels is not null && axis.Labels.Count > 0)
            {
                columnCount = axis.Labels.Count;
                longestLabel = FindLongestLabelLength(axis.Labels);
            }

            double columnWidth = (chartWidth - YAxisAreaWidth) / columnCount;

            double fittingTextSize = (columnWidth - XAxisLabelGap) / (longestLabel * XAxisCharacterWidth);

            axis.ForceStepToMin = fittingTextSize >= XAxisMinimumTextSize;

            if (axis.ForceStepToMin)
            {
                axis.TextSize = Math.Min(fittingTextSize, AxisTextSize);
            }
            else
            {
                axis.TextSize = AxisTextSize;
            }
        }
    }

    [RelayCommand]
    private void GoToAPILogin()
    {
        _navigationService.NavigateTo(RouteNameOptions, parameter: 1);
    }

    private void OnSettingsChanged(object? sender, AppConfig config)
    {
        if (_disposed is false)
        {
            // Read the latest settings on the UI thread: the snapshot of this event may already be outdated.
            _uiDispatcher.TryEnqueue(ApplyCredentialChange);
        }
    }

    private void ApplyCredentialChange()
    {
        GeneralSettings settings = _settingsStore.Current.Settings;

        (string Username, string ApiKey) credentials = CredentialsOf(settings);

        // Also another account with valid credentials counts as a change: its points have to be loaded.
        if (_disposed || credentials == _apiCredentials)
        {
            return;
        }

        _apiCredentials = credentials;
        _isApiConfigured = settings.HasApiCredentials;

        ClearEarnings();
        OnPropertyChanged(nameof(ChartTitle));

        if (_isApiConfigured)
        {
            Task.Run(LoadDataAsync);
            return;
        }

        ClockNextEarningsRefresh = string.Empty;
    }

    private static (string Username, string ApiKey) CredentialsOf(GeneralSettings settings)
    {
        return (settings.ApiUsername, settings.ApiKey);
    }

    private void ClearEarnings()
    {
        ResetChart();
        _cachedEarnings = null;
        UpdateChartData();
        EarningsThisDaySum = DefaultPlaceholderDash;
        EarningsThisMonthSum = DefaultPlaceholderDash;
        EarningsThisYearSum = DefaultPlaceholderDash;
    }

    // The timer reloads at minute 5 of every hour.
    private static DateTime NextRefreshAfter(DateTime now)
    {
        DateTime refresh = now.Date.AddHours(now.Hour).AddMinutes(EarningsRefreshTriggerMinute);

        return refresh > now ? refresh : refresh.AddHours(1);
    }

    private double[] GenerateFakeEarningsData()
    {
        Random random = new(SelectedPivotIndex);

        DateTime now = Now;

        int count = SelectedPivotIndex switch
        {
            0 => 24,
            1 => DateTime.DaysInMonth(now.Year, now.Month),
            2 => 12,
            _ => 0
        };

        double[] earningsValuesForPivot = new double[count];

        for (int index = 0; index < count; index++)
        {
            earningsValuesForPivot[index] = SelectedPivotIndex switch
            {
                0 => random.Next(500, 801),
                1 => random.Next(12000, 17001),
                2 => random.Next(500000, 650001),
                _ => 0
            };
        }

        return earningsValuesForPivot;
    }

    private double[] GetRealEarningsData()
    {
        return SelectedPivotIndex switch
        {
            0 => _cachedEarnings!.HourlyEarnings,
            1 => _cachedEarnings!.DailyEarnings,
            2 => _cachedEarnings!.MonthlyEarnings,
            _ => []
        };
    }

    private ICartesianAxis[][] BuildXAxesForAllPivots()
    {
        string[] dayOfMonthLabels = new string[DaysPerMonthLabelCount];

        for (int day = 1; day <= DaysPerMonthLabelCount; day++)
        {
            dayOfMonthLabels[day - 1] = day.ToString(CultureInfo.InvariantCulture);
        }

        string monthsString = _localization.RetrieveString(KeyChartMonthsShort);

        string[] monthLabels;

        if (string.IsNullOrEmpty(monthsString))
        {
            monthLabels = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames[..12];
        }
        else
        {
            monthLabels = monthsString.Split(',');
        }

        return
        [
            [CreateXAxis(KeyChartXAxisTime)],
            [CreateXAxis(KeyChartXAxisDay, dayOfMonthLabels)],
            [CreateXAxis(KeyChartXAxisMonth, monthLabels)]
        ];
    }

    /// <summary>
    /// The forced step labels every column; on its own, the chart leaves out labels even if they fit
    /// (see <see cref="FitXAxisLabels"/>).
    /// </summary>
    private Axis CreateXAxis(string nameKey, string[]? labels = null)
    {
        return new()
        {
            ForceStepToMin = true,
            Labels = labels,
            LabelsRotation = 0,
            MinStep = XAxisStep,
            Name = _localization.RetrieveString(nameKey),
            NameTextSize = AxisTextSize,
            ShowSeparatorLines = false,
            TextSize = AxisTextSize
        };
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "UI background task and timer tick boundary for refreshing overview earnings and IP statistics.")]
    private async Task LoadDataAsync()
    {
        try
        {
            IpInfoData? ipInfo = null;
            EarningsData? earnings = null;

            if (UseScreenshotFakeData is false)
            {
                Task<EarningsData?> earningsTask = _accountService.RetrieveEarningsAsync();

                Task<IpInfoData?> ipInfoTask = _accountService.RetrieveIpInfoAsync();

                await Task.WhenAll(earningsTask, ipInfoTask).ConfigureAwait(false);

                earnings = await earningsTask.ConfigureAwait(false);

                ipInfo = await ipInfoTask.ConfigureAwait(false);
            }

            // The cached earnings are only read and written on the UI thread.
            _uiDispatcher.TryEnqueue(() => ApplyLoadedData(ipInfo, earnings));
        }
        catch (Exception exception)
        {
            _logger.LogEarningsRefreshFailed(exception);
        }
    }

    private void ApplyLoadedData(IpInfoData? ipInfo, EarningsData? earnings)
    {
        // A failed retrieval keeps the last values; the line with the next refresh says that it failed.
        bool retrievalFailed = UseScreenshotFakeData is false && earnings is null;

        if (UseScreenshotFakeData is false && earnings is not null)
        {
            _cachedEarnings = earnings;
        }

        if (ipInfo is not null)
        {
            IpAddress = ipInfo.IpAddress;
            Host = ipInfo.Hostname;
            CountryCode = ipInfo.CountryCode;
            CountryName = ipInfo.CountryName;
        }

        if (UseScreenshotFakeData)
        {
            EarningsThisDaySum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, 16450);
            EarningsThisMonthSum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, 425800);
            EarningsThisYearSum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, 5120000);

            UpdateChartData();
        }
        else if (_cachedEarnings is not null)
        {
            EarningsThisDaySum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, _cachedEarnings.TodaySum);
            EarningsThisMonthSum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, _cachedEarnings.MonthlySum);
            EarningsThisYearSum = string.Format(CultureInfo.CurrentCulture, EarningsNumberFormat, _cachedEarnings.YearlySum);

            UpdateChartData();
        }

        DateTime now = Now;

        CurrentMonth = now.ToString(DateFormatMonthFull, CultureInfo.CurrentCulture);

        CurrentYear = now.ToString(DateFormatYearFull, CultureInfo.CurrentCulture);

        string nextRefreshKey = KeyGeneralNextRefresh;

        if (retrievalFailed)
        {
            nextRefreshKey = KeyEarningsLoadFailed;
        }

        string nextRefreshTimeFormat = _localization.RetrieveString(nextRefreshKey);

        if (_isApiConfigured)
        {
            string nextRefreshTime = NextRefreshAfter(now).ToString(DateFormatTimeHourMinute, CultureInfo.CurrentCulture);

            ClockNextEarningsRefresh = string.Format(CultureInfo.CurrentCulture, nextRefreshTimeFormat, nextRefreshTime);
        }
        else
        {
            ClockNextEarningsRefresh = string.Empty;
        }

        // The title contains the date, which changes while the app runs for days.
        OnPropertyChanged(nameof(ChartTitle));
    }

    partial void OnSelectedPivotIndexChanged(int value)
    {
        UpdateChartData();
    }

    private void OnTimerTick(object? sender, EventArgs eventArgs)
    {
        if (_disposed)
        {
            return;
        }

        // Compared with the due time instead of one exact second: a busy or minimized window can skip timer ticks.
        DateTime now = Now;

        if (now < _nextRefreshDue)
        {
            return;
        }

        if (now.Date != _lastRefreshDate)
        {
            // Yesterday's hourly values must not stand under today's title until the new values arrive.
            ResetChart();

            _cachedEarnings = null;
        }

        _lastRefreshDate = now.Date;

        _nextRefreshDue = NextRefreshAfter(now);

        Task.Run(LoadDataAsync);
    }

    private void ResetChart()
    {
        foreach (ObservableValue chartValue in _chartValues)
        {
            chartValue.Value = 0;
        }
    }

    private void SyncChartValues(double[] earningsValuesForPivot)
    {
        while (_chartValues.Count < earningsValuesForPivot.Length)
        {
            _chartValues.Add(new ObservableValue(0));
        }

        while (_chartValues.Count > earningsValuesForPivot.Length)
        {
            _chartValues.RemoveAt(_chartValues.Count - 1);
        }

        for (int index = 0; index < earningsValuesForPivot.Length; index++)
        {
            // LiveCharts stores chart points as nullable double?; treat an unset point as 0.0 when checking for changes.
            double currentValue = _chartValues[index].Value ?? 0.0;

            if (Math.Abs(currentValue - earningsValuesForPivot[index]) > ChartValueChangeEpsilon)
            {
                _chartValues[index].Value = earningsValuesForPivot[index];
            }
        }
    }

    private void UpdateChartData()
    {
        if (_cachedEarnings is null && UseScreenshotFakeData is false)
        {
            return;
        }

        double[] earningsValuesForPivot;

        if (UseScreenshotFakeData)
        {
            earningsValuesForPivot = GenerateFakeEarningsData();
        }
        else
        {
            earningsValuesForPivot = GetRealEarningsData();
        }

        SyncChartValues(earningsValuesForPivot);
    }

    private static void ApplyAxisLabelColor(Axis axis, uint labelColor)
    {
        axis.LabelsPaint = new SolidColorPaint(new SKColor(labelColor));
        axis.NamePaint = new SolidColorPaint(new SKColor(labelColor));
    }

    private IEnumerable<Axis> GetAllXAxes()
    {
        foreach (ICartesianAxis[] axes in _xAxesByPivotIndex)
        {
            foreach (Axis axis in axes.OfType<Axis>())
            {
                yield return axis;
            }
        }
    }

    private static int FindLongestLabelLength(IEnumerable<string> labels)
    {
        int longestLength = 0;

        foreach (string label in labels)
        {
            if (label.Length > longestLength)
            {
                longestLength = label.Length;
            }
        }

        return longestLength;
    }
}
