using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace eBRestarter.XUnit.Test.Shared.TestDoubles;

/// <summary>
/// Creates an NTFS directory junction like <c>mklink /J</c>, without administrator rights and without starting a
/// process. Tests use it to check that code does not follow a junction out of the folder it works on.
/// </summary>
internal static partial class DirectoryJunction
{
    private const uint GenericWrite = 0x40000000;
    private const uint OpenExisting = 3;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint SetReparsePointControlCode = 0x000900A4;
    private const uint MountPointReparseTag = 0xA0000003;
    private const int ReparseHeaderLength = 8;
    private const int MountPointHeaderLength = 8;

    /// <summary>
    /// Creates the empty folder <paramref name="junctionPath"/> and turns it into a junction to <paramref name="targetPath"/>.
    /// </summary>
    public static void Create(string junctionPath, string targetPath)
    {
        string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetPath));
        byte[] substituteName = Encoding.Unicode.GetBytes(@"\??\" + target);
        byte[] printName = Encoding.Unicode.GetBytes(target);
        int namesLength = substituteName.Length + sizeof(char) + printName.Length + sizeof(char);
        int namesStart = ReparseHeaderLength + MountPointHeaderLength;

        // REPARSE_DATA_BUFFER with a MountPointReparseBuffer; both names end with a null character.
        byte[] buffer = new byte[namesStart + namesLength];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(0), MountPointReparseTag);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(4), (ushort)(MountPointHeaderLength + namesLength));
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(8), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(10), (ushort)substituteName.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(12), (ushort)(substituteName.Length + sizeof(char)));
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(14), (ushort)printName.Length);
        substituteName.CopyTo(buffer, namesStart);
        printName.CopyTo(buffer, namesStart + substituteName.Length + sizeof(char));

        Directory.CreateDirectory(junctionPath);

        using SafeFileHandle folder = CreateFile(
            junctionPath, GenericWrite, 0, IntPtr.Zero, OpenExisting, FileFlagOpenReparsePoint | FileFlagBackupSemantics, IntPtr.Zero);

        if (folder.IsInvalid)
        {
            throw new IOException($"The folder for the junction could not be opened (error {Marshal.GetLastPInvokeError()}).");
        }

        if (!DeviceIoControl(folder, SetReparsePointControlCode, buffer, (uint)buffer.Length, IntPtr.Zero, 0, out _, IntPtr.Zero))
        {
            throw new IOException($"The junction could not be created (error {Marshal.GetLastPInvokeError()}).");
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(
        SafeFileHandle device,
        uint controlCode,
        byte[] inBuffer,
        uint inBufferSize,
        IntPtr outBuffer,
        uint outBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);
}
