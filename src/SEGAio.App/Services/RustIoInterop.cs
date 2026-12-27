using System.Runtime.InteropServices;
using System.Text;

namespace SEGAio.Services;

/// <summary>
/// P/Invoke 桥到 native/rust_io.dll（与 Flutter 版共用同一原生库）。
/// 回调签名与 Dart 侧一致：void (*)(const char* json)，字符串由 Rust
/// 分配、回调内须在返回前拷出并调用 rust_io_free_string 释放。
/// </summary>
internal static partial class RustIoInterop
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void RevealerCallback(IntPtr jsonPtr);

    // 委托实例必须常驻，否则运行时可能在回调期间回收。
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
