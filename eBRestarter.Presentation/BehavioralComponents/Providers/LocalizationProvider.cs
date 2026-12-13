using eBRestarter.Application.Common.Attributes;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Globalization;

namespace eBRestarter.Presentation.BehavioralComponents.Providers;

/// <summary>
/// Localized UI texts with a cache. A found text stays cached for an hour, a missing one for five minutes, and a
/// change of the UI language empties the cache. A key without a text is shown as "[key]".
/// </summary>
public sealed class LocalizationProvider : ILocalizationProvider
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

    public int CachedEntriesCount
    {
        get { return _resourceStringCache.Count; }
    }

    public long CacheHits
    {
        get { return Volatile.Read(ref _cacheHits); }
    }

    public long CacheMisses
    {
        get { return Volatile.Read(ref _cacheMisses); }
    }

    public long CacheEvictions
    {
        get { return Volatile.Read(ref _cacheEvictions); }
    }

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

            TryEvictCacheEntry(key);
        }

        Interlocked.Increment(ref _cacheMisses);

        EnsureCacheCapacity();

        string resolvedValue = ResolveResourceString(key);

        TimeSpan cacheDuration = resolvedValue.StartsWith(FallbackBracket) ? MissingKeyTtl : CacheEntryTtl;

        long expirationTimestamp = now + (long)(cacheDuration.TotalSeconds * _timeProvider.TimestampFrequency);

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

        if (string.Equals(_currentLanguage, activeLanguage, StringComparison.Ordinal) is false)
        {
            lock (_cacheLock)
            {
                if (string.Equals(_currentLanguage, activeLanguage, StringComparison.Ordinal) is false)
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

            foreach (KeyValuePair<string, CacheEntry> cacheEntry in _resourceStringCache)
            {
                if (now >= cacheEntry.Value.ExpirationTimestamp)
                {
                    TryEvictCacheEntry(cacheEntry.Key);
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

                    if (TryEvictCacheEntry(key))
                    {
                        toEvict--;
                    }
                }
            }
        }
    }

    private bool TryEvictCacheEntry(string key)
    {
        if (_resourceStringCache.TryRemove(key, out _) is false)
        {
            return false;
        }

        Interlocked.Increment(ref _cacheEvictions);

        return true;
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

            _logger.LogLocalizationLookupFailed(null, resourceKey, "no value in the current language");

            return $"[{resourceKey}]";
        }
        catch (Exception exception)
        {
            _logger.LogLocalizationLookupFailed(exception, resourceKey, "lookup failed");

            return $"[{resourceKey}]";
        }
    }

}
