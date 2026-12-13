using System.Buffers.Binary;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Converts between the color components of the view and the ARGB values (0xAARRGGBB) of the presentation layer.
/// </summary>
public static class ArgbColorHelper
{
    public static uint ToArgb(byte alpha, byte red, byte green, byte blue)
    {
        return (uint)alpha << 24 | (uint)red << 16 | (uint)green << 8 | blue;
    }

    public static (byte Alpha, byte Red, byte Green, byte Blue) ToComponents(uint argb)
    {
        Span<byte> components = stackalloc byte[sizeof(uint)];

        BinaryPrimitives.WriteUInt32BigEndian(components, argb);

        return (components[0], components[1], components[2], components[3]);
    }
}
