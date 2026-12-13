using System.Collections.Concurrent;
using System.Globalization;
using System.Threading;

using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

namespace eBRestarter.Presentation.BehavioralComponents.Providers;

/// <summary>
/// Localized UI texts with a cache. A found text stays cached for an hour, a missing one for five minutes, and a
/// change of the UI language empties the cache. A key without a text is shown as "[key]".
/// </summary>
public sealed partial class LocalizationProvider : ILocalizationProvider
{
    private const int CacheEvictionBatchSize = 250;
    private const int MaxCacheEntries = 500;

    private const char FallbackBracket = '[';

    private static readonly TimeSpan CacheEntryTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan MissingKeyTtl = TimeSpan.FromMinutes(5);

    private readonly ILogger<LocalizationProvider> _logger;
    private readonly IStringResourceSource _resourceSource;
    private readonly TimeProvider _timeProvider;

    private readonly Lock _cacheLock = new();

    private readonly ConcurrentDictionary<string, CacheEntry> _resourceStringCache = new(StringComparer.Ordinal);
    private string _currentLanguage;

    private long _cacheHits;
    private long _cacheMisses;
    private long _cacheEvictions;

    private readonly record struct CacheEntry(string Value, long ExpirationTimestamp);

    public LocalizationProvider(
        IStringResourceSource resourceSource,
        ILogger<LocalizationProvider> logger,
        TimeProvider timeProvider)
    {
        _logger = logger;
        _resourceSource = resourceSource;
        _timeProvider = timeProvider;

        _currentLanguage = ResolveActiveLanguage();
        _resourceSource.UseLanguage(_currentLanguage);
    }

    public int CachedEntriesCount => _resourceStringCache.Count;

    public long CacheHits => Volatile.Read(ref _cacheHits);

    public long CacheMisses => Volatile.Read(ref _cacheMisses);

    public long CacheEvictions => Volatile.Read(ref _cacheEvictions);

    public string RetrieveString(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        EnsureLanguageSynchronization();

        long now = _timeProvider.GetTimestamp();

        if (_resourceStringCache.TryGetValue(key, out CacheEntry entry))
        {
            if (now < entry.ExpirationTimestamp)
            {
                Interlocked.Increment(ref _cacheHits);
                return entry.Value;
            }

            _resourceStringCache.TryRemove(key, out _);
            Interlocked.Increment(ref _cacheEvictions);
        }

        Interlocked.Increment(ref _cacheMisses);

        EnsureCacheCapacity();

        string resolvedValue = ResolveResourceString(key);
        TimeSpan ttl = resolvedValue.StartsWith(FallbackBracket) ? MissingKeyTtl : CacheEntryTtl;
        long expirationTimestamp = now + (long)(ttl.TotalSeconds * _timeProvider.TimestampFrequency);

        _resourceStringCache[key] = new CacheEntry(resolvedValue, expirationTimestamp);
        return resolvedValue;
    }

    public void ClearCache()
    {
        lock (_cacheLock)
        {
            _resourceStringCache.Clear();
        }
    }

    /// <summary>
    /// The language the user chose for the app, otherwise the UI language of the current thread.
    /// </summary>
    private string ResolveActiveLanguage()
    {
        string activeLanguage = _resourceSource.LanguageOverride;
        if (string.IsNullOrEmpty(activeLanguage))
        {
            activeLanguage = CultureInfo.CurrentUICulture.Name;
        }

        return activeLanguage;
    }

    private void EnsureLanguageSynchronization()
    {
        string activeLanguage = ResolveActiveLanguage();

        if (!string.Equals(_currentLanguage, activeLanguage, StringComparison.Ordinal))
        {
            lock (_cacheLock)
            {
                if (!string.Equals(_currentLanguage, activeLanguage, StringComparison.Ordinal))
                {
                    _currentLanguage = activeLanguage;
                    _resourceSource.UseLanguage(activeLanguage);
                    int evictedCount = _resourceStringCache.Count;
                    _resourceStringCache.Clear();
                    Interlocked.Add(ref _cacheEvictions, evictedCount);
                }
            }
        }
    }

    private void EnsureCacheCapacity()
    {
        if (_resourceStringCache.Count < MaxCacheEntries)
        {
            return;
        }

        lock (_cacheLock)
        {
            if (_resourceStringCache.Count < MaxCacheEntries)
            {
                return;
            }

            long now = _timeProvider.GetTimestamp();

            foreach (KeyValuePair<string, CacheEntry> kvp in _resourceStringCache)
            {
                if (now >= kvp.Value.ExpirationTimestamp)
                {
                    if (_resourceStringCache.TryRemove(kvp.Key, out _))
                    {
                        Interlocked.Increment(ref _cacheEvictions);
                    }
                }
            }

            if (_resourceStringCache.Count >= MaxCacheEntries)
            {
                int toEvict = _resourceStringCache.Count - (MaxCacheEntries - CacheEvictionBatchSize);
                foreach (string key in _resourceStringCache.Keys)
                {
                    if (toEvict <= 0)
                    {
                        break;
                    }

                    if (_resourceStringCache.TryRemove(key, out _))
                    {
                        Interlocked.Increment(ref _cacheEvictions);
                        toEvict--;
                    }
                }
            }
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "Degradation fallback returning bracketed resource key if resource resolution fails.")]
    private string ResolveResourceString(string resourceKey)
    {
        try
        {
            if (_resourceSource.FindString(resourceKey) is { } resolvedValue)
            {
                return resolvedValue;
            }

            LogLocalizationLookupFailed(null, resourceKey, "no value in the current language");

            return $"[{resourceKey}]";
        }
        catch (Exception exception)
        {
            LogLocalizationLookupFailed(exception, resourceKey, "lookup failed");

            return $"[{resourceKey}]";
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.UserInterface.LocalizationLookupFailed,
        Level = LogLevel.Warning,
        Message = "Resource key {ResourceKey} could not be resolved ({Reason}); showing the bracketed key instead.")]
    private partial void LogLocalizationLookupFailed(Exception? exception, string resourceKey, string reason);
}
