namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Input filter for text boxes that only accept the digits 0 to 9.
/// </summary>
public static class NumericInputHelper
{
    /// <summary>
    /// Removes every character that is not an ASCII digit. Returns <see langword="false"/> if the text is empty or
    /// already consists of digits only, so the text box does not need to change.
    /// </summary>
    /// <param name="text">The current text of the text box.</param>
    /// <param name="selectionStart">The current caret position.</param>
    /// <param name="digits">The digits of <paramref name="text"/> in their order.</param>
    /// <param name="caret">The caret position, kept within the shorter text.</param>
    public static bool TryRemoveNonDigits(string? text, int selectionStart, out string digits, out int caret)
    {
        digits = string.Empty;
        caret = selectionStart;

        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        ReadOnlySpan<char> span = text.AsSpan();

        if (!HasNonDigits(span))
        {
            return false;
        }

        digits = RemoveNonDigits(span);
        caret = Math.Min(selectionStart, digits.Length);
        return true;
    }

    private static bool HasNonDigits(ReadOnlySpan<char> span)
    {
        foreach (char c in span)
        {
            if (!char.IsAsciiDigit(c))
            {
                return true;
            }
        }

        return false;
    }

    private static string RemoveNonDigits(ReadOnlySpan<char> source)
    {
        int digitCount = 0;
        foreach (char c in source)
        {
            if (char.IsAsciiDigit(c))
            {
                digitCount++;
            }
        }

        if (digitCount == 0)
        {
            return string.Empty;
        }

        return string.Create(digitCount, source, static (destination, span) =>
        {
            int index = 0;
            foreach (char c in span)
            {
                if (char.IsAsciiDigit(c))
                {
                    destination[index++] = c;
                }
            }
        });
    }
}
