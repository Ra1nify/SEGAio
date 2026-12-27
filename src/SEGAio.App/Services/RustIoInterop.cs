using System.Runtime.InteropServices;
using System.Text;

namespace SEGAio.Services;

/// <summary>
/// </summary>
internal static partial class RustIoInterop
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void RevealerCallback(IntPtr jsonPtr);

    internal static RevealerCallback? CallbackHandler { get; set; }

    [LibraryImport("rust_io.dll", EntryPoint = "rust_io_register_callback")]
    internal static partial void RegisterCallback(
        [MarshalAs(UnmanagedType.FunctionPtr)] RevealerCallback cb);

    [LibraryImport("rust_io.dll", EntryPoint = "rust_io_start", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int Start(string configJson);

    [LibraryImport("rust_io.dll", EntryPoint = "rust_io_stop")]
    internal static partial int Stop();

    [LibraryImport("rust_io.dll", EntryPoint = "rust_io_free_string")]
    internal static partial void FreeString(IntPtr ptr);

    internal static string PtrToString(IntPtr ptr) =>
        ptr == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
}
