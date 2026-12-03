using System.Globalization;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

/// <summary>
/// Sets the current culture and UI culture until it is disposed, so that formatted texts do not depend on the machine.
/// </summary>
internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _previousCulture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _previousUICulture = CultureInfo.CurrentUICulture;

    public CultureScope(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static CultureScope Invariant() => new(CultureInfo.InvariantCulture);

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _previousCulture;
        CultureInfo.CurrentUICulture = _previousUICulture;
    }
}
