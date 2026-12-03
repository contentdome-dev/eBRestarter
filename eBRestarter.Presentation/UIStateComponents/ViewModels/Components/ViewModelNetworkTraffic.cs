using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Models.DisplayModels;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Components;

public sealed partial class ViewModelNetworkTraffic : ObservableObject, IDisposable
{
    private const string NetworkCardDefaultForegroundHex = "#FFFFFF";
    private const string NetworkCardPrefixResourceKey = "Network_CardPrefix";
    private const string NetworkNotAvailableResourceKey = "Network_NotAvailable";
    private const string NetworkOfflineForegroundHex = "#FF0000";
    private const string NetworkReceivedResourceKey = "Network_Received";
    private const string NetworkSentResourceKey = "Network_Sent";
    private const double NetworkStatsPollIntervalMilliseconds = 1000;
    private const string OfflineDataPlaceholder = "-";

    private readonly ILocalizationProvider _localizationService;
    private readonly ILogger<ViewModelNetworkTraffic> _logger;
    private readonly IInboundPortNetworkInfoProvider _networkService;

    private readonly IUiDispatcher _uiDispatcher;
    private readonly IUiTimer _timer;

    private volatile bool _disposed;


    public ObservableCollection<NetworkCardDisplayModel> NetworkCards { get; } = [];

    public ViewModelNetworkTraffic(
        ILocalizationProvider localizationService,
        ILogger<ViewModelNetworkTraffic> logger,
        IInboundPortNetworkInfoProvider networkService,
        IUiDispatcher uiDispatcher)
    {
        _localizationService = localizationService;
        _logger = logger;
        _networkService = networkService;

        _uiDispatcher = uiDispatcher;

        _timer = _uiDispatcher.CreateTimer(TimeSpan.FromMilliseconds(NetworkStatsPollIntervalMilliseconds));
        _timer.Tick += OnTimerTick;
        _timer.Start();

        Task.Run(PerformUpdate);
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

        GC.SuppressFinalize(this);
    }

    public void StartPolling()
    {
        if (_disposed)
        {
            return;
        }

        _timer.Start();
        Task.Run(PerformUpdate);
    }

    public void StopPolling()
    {
        if (_disposed)
        {
            return;
        }

        _timer.Stop();
    }

    private void ApplyDataToUi(bool isNetworkAvailable, IReadOnlyList<NetworkStats>? stats)
    {
        if (!isNetworkAvailable || stats is null)
        {
            ShowOfflineState();
            return;
        }

        string adapterNamePrefix = _localizationService.RetrieveString(NetworkCardPrefixResourceKey);
        string receivedPrefix = _localizationService.RetrieveString(NetworkReceivedResourceKey);
        string sentPrefix = _localizationService.RetrieveString(NetworkSentResourceKey);

        var activeIds = stats.Select(networkStat => $"{adapterNamePrefix}: {networkStat.Name}").ToHashSet(StringComparer.Ordinal);

        var cardsToRemove = NetworkCards.Where(card => !activeIds.Contains(card.AdapterName)).ToList();

        foreach (var cardToRemove in cardsToRemove)
        {
            NetworkCards.Remove(cardToRemove);
        }

        foreach (var stat in stats)
        {
            string name = $"{adapterNamePrefix}: {stat.Name}";
            var existingCard = NetworkCards.FirstOrDefault(card => string.Equals(card.AdapterName, name, StringComparison.Ordinal));

            string received = $"{receivedPrefix}: {stat.BytesReceived.ToSizeSuffix()}";
            string sent = $"{sentPrefix}: {stat.BytesSent.ToSizeSuffix()}";

            if (existingCard is not null)
            {
                existingCard.ReceivedData = received;
                existingCard.SentData = sent;
                existingCard.ForegroundColor = NetworkCardDefaultForegroundHex;
                continue;
            }

            NetworkCards.Add(new NetworkCardDisplayModel
            {
                AdapterName = name,
                ReceivedData = received,
                SentData = sent,
                ForegroundColor = NetworkCardDefaultForegroundHex
            });
        }
    }

    private void OnTimerTick(object? sender, EventArgs eventArgs)
    {
        if (_disposed)
        {
            return;
        }

        // The tick runs on the UI thread; reading the network statistics must not block it.
        Task.Run(PerformUpdate);
    }

    [ExceptionBoundary(ExceptionBoundaryKind.ThreadRoot, Justification = "Timer elapsed callback boundary for polling network interface statistics.")]
    private void PerformUpdate()
    {
        bool isAvailable = false;
        List<NetworkStats>? currentStats = null;

        try
        {
            isAvailable = _networkService.IsNetworkAvailable();

            if (isAvailable)
            {
                currentStats = [.. _networkService.RetrieveActiveInterfaces()];
            }
        }
        catch (Exception exception)
        {
            _logger.LogDebug(
                LogEventIds.UserInterface.ViewModelOperationFailed,
                exception,
                "Reading network interface statistics failed.");

            isAvailable = false;
        }

        _uiDispatcher.TryEnqueue(() => ApplyDataToUi(isAvailable, currentStats));
    }

    private void ShowOfflineState()
    {
        string adapterNamePrefix = _localizationService.RetrieveString(NetworkCardPrefixResourceKey);
        string notAvailableLabel = _localizationService.RetrieveString(NetworkNotAvailableResourceKey);
        string receivedPrefix = _localizationService.RetrieveString(NetworkReceivedResourceKey);
        string sentPrefix = _localizationService.RetrieveString(NetworkSentResourceKey);

        string fullName = $"{adapterNamePrefix}: {notAvailableLabel}";

        if (NetworkCards.Count == 1 && NetworkCards[0].AdapterName == fullName)
        {
            return;
        }

        NetworkCards.Clear();

        NetworkCards.Add(new NetworkCardDisplayModel
        {
            AdapterName = fullName,
            ReceivedData = $"{receivedPrefix}: {OfflineDataPlaceholder}",
            SentData = $"{sentPrefix}: {OfflineDataPlaceholder}",
            ForegroundColor = NetworkOfflineForegroundHex
        });
    }
}
