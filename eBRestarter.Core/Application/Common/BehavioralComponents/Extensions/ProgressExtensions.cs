namespace eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;

public static class ProgressExtensions
{
    /// <summary>
    /// Returns a progress that converts every report with <paramref name="convert"/> and passes it on to
    /// <paramref name="target"/> on the reporting thread. Unlike <see cref="Progress{T}"/>, it does not post the
    /// reports, so they keep their order relative to reports that are sent to <paramref name="target"/> directly.
    /// </summary>
    public static IProgress<TSource> Convert<TSource, TTarget>(this IProgress<TTarget> target, Func<TSource, TTarget> convert)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(convert);

        return new ConvertingProgress<TSource, TTarget>(target, convert);
    }

    private sealed class ConvertingProgress<TSource, TTarget>(IProgress<TTarget> target, Func<TSource, TTarget> convert) : IProgress<TSource>
    {
        public void Report(TSource value) => target.Report(convert(value));
    }
}
