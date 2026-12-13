namespace eBRestarter.Application.Common.BehavioralComponents.Extensions;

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

    private sealed class ConvertingProgress<TSource, TTarget> : IProgress<TSource>
    {
        private readonly IProgress<TTarget> _target;
        private readonly Func<TSource, TTarget> _convert;

        public ConvertingProgress(IProgress<TTarget> target, Func<TSource, TTarget> convert)
        {
            _target = target;
            _convert = convert;
        }

        public void Report(TSource value)
        {
            _target.Report(_convert(value));
        }
    }
}
