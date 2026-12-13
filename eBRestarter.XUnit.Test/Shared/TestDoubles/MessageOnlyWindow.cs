using System.Runtime.InteropServices;

namespace eBRestarter.XUnit.Test.Shared.TestDoubles;

/// <summary>
/// A hidden message-only window owned by the test thread. Its handle can be given to code that posts
/// WM_CLOSE, so the message never reaches a window of a real program.
/// </summary>
internal sealed partial class MessageOnlyWindow : IDisposable
{
    private const uint RemoveMessage = 0x0001;
    private const uint WindowCloseMessage = 0x0010;

    private static readonly IntPtr MessageOnlyParent = new(-3);

    private MessageOnlyWindow(IntPtr handle)
    {
        Handle = handle;
    }

    public IntPtr Handle { get; }

    public static MessageOnlyWindow Create()
    {
        IntPtr handle = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, MessageOnlyParent, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException($"The message-only window could not be created (error {Marshal.GetLastPInvokeError()}).");
        }

        return new MessageOnlyWindow(handle);
    }

    /// <summary>
    /// Removes a pending WM_CLOSE from the queue; only works on the thread that created the window.
    /// </summary>
    public bool TakeCloseMessage() => PeekMessage(out _, Handle, WindowCloseMessage, WindowCloseMessage, RemoveMessage);

    public void Dispose()
    {
        DestroyWindow(Handle);
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial IntPtr CreateWindowEx(
        uint extendedStyle,
        string className,
        string? windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr parameter);

    [LibraryImport("user32.dll", EntryPoint = "DestroyWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(out NativeMessage message, IntPtr window, uint filterMin, uint filterMax, uint removeMessage);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr Window;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
        public uint Private;
    }
}
