using System.Runtime.InteropServices;

namespace Cordless.Interop;

public enum EDataFlow
{
    Render = 0,
    Capture = 1,
    All = 2,
}

public enum ERole
{
    Console = 0,
    Multimedia = 1,
    Communications = 2,
}

[Flags]
internal enum DeviceState : uint
{
    Active = 0x00000001,
    Disabled = 0x00000002,
    NotPresent = 0x00000004,
    Unplugged = 0x00000008,
    All = 0x0000000F,
}

internal enum StorageAccessMode : uint
{
    Read = 0x00000000,
    Write = 0x00000001,
    ReadWrite = 0x00000002,
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct PropertyKey(Guid formatId, uint propertyId)
{
    public readonly Guid FormatId = formatId;
    public readonly uint PropertyId = propertyId;

    // PKEY_Device_FriendlyName: {A45C254E-DF1C-4EFD-8020-67D146A850E0}, 14
    public static readonly PropertyKey DeviceFriendlyName =
        new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropVariant : IDisposable
{
    private const ushort VtLpwstr = 31;

    public ushort VariantType;
    private readonly ushort _reserved1;
    private readonly ushort _reserved2;
    private readonly ushort _reserved3;
    public IntPtr PointerValue;
    private readonly int _padding;

    public readonly string? GetStringValue() =>
        VariantType == VtLpwstr && PointerValue != IntPtr.Zero
            ? Marshal.PtrToStringUni(PointerValue)
            : null;

    public void Dispose()
    {
        _ = NativeMethods.PropVariantClear(ref this);
    }
}

internal static partial class NativeMethods
{
    internal const int S_OK = 0;
    internal const int HResultElementNotFound = unchecked((int)0x80070490);

    [LibraryImport("ole32.dll")]
    internal static partial int PropVariantClear(ref PropVariant pvar);
}
