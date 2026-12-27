using System.Runtime.InteropServices;

namespace SEGAio.Services;

/// <summary>
/// P/Invoke 桥到 native/src/launcher.rs（rust_io.dll，与 Flutter 版
/// lib/shared/bridge/launcher_ffi.dart 语义一致）：以 CREATE_NO_WINDOW 隐藏窗口
/// 执行 <c>cmd.exe /c call &lt;bat&gt;</c>（stdin=nul 使 pause 立即通过），
/// stdout/stderr 逐行经回调携带实例 id 推回，退出时另行回调退出码。
/// 回调在 Rust 线程触发，订阅方须自行切回 UI 线程；行字符串由 Rust 分配，
/// 回调内先拷出再调 rust_io_free_string 释放（与 Dart 侧一致）。
/// </summary>
internal static partial class LauncherInterop
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void LineCallback(int id, IntPtr linePtr);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ExitCallback(int id, int code);

    // 委托实例必须常驻，否则运行时可能在回调期间回收（与 RustIoInterop 同约定）。
    internal static LineCallback? LineHandler { get; set; }
    internal static ExitCallback? ExitHandler { get; set; }

    /// <summary>逐行输出事件（Rust 线程触发，参数为实例 id 与行文本）。</summary>
    public static event Action<int, string>? LineReceived;

    /// <summary>cmd 退出事件（Rust 线程触发，参数为实例 id 与退出码）。</summary>
    public static event Action<int, int>? Exited;

    private static int _nextId;
    private static bool _registered;

    [LibraryImport("rust_io.dll", EntryPoint = "launcher_register_callbacks")]
    internal static partial void RegisterCallbacks(
        [MarshalAs(UnmanagedType.FunctionPtr)] LineCallback onLine,
        [MarshalAs(UnmanagedType.FunctionPtr)] ExitCallback onExit);

    /// <summary>启动隐藏窗口的 cmd 执行 [batPath]，工作目录 [workDir]；返回实例 id(&gt;0) 或 0(失败)。</summary>
    [LibraryImport("rust_io.dll", EntryPoint = "launcher_start", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int StartNative(int id, string batPath, string workDir);

    [LibraryImport("rust_io.dll", EntryPoint = "launcher_stop")]
    internal static partial int StopNative(int id);

    /// <summary>分配实例 id 并启动；启动失败返回 0（与 Dart 版 LauncherFfi.start 一致）。</summary>
    public static int Start(string batPath, string workDir)
    {
        EnsureRegistered();
        var id = Interlocked.Increment(ref _nextId);
        try
        {
            return StartNative(id, batPath, workDir) == 0 ? id : 0;
        }
        catch (DllNotFoundException)
        {
            return 0;
        }
        catch (EntryPointNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>终止指定实例的 cmd 进程（不存在则无操作）。</summary>
    public static void Stop(int id)
    {
        if (id <= 0) return;
        try
        {
            StopNative(id);
        }
        catch (DllNotFoundException)
        {
            // 原生库不可用时静默跳过（与 Dart 版 _available 短路一致）
        }
        catch (EntryPointNotFoundException)
        {
        }
    }

    private static void EnsureRegistered()
    {
        if (_registered) return;
        _registered = true;
        LineHandler ??= OnLineNative;
        ExitHandler ??= OnExitNative;
        RegisterCallbacks(LineHandler, ExitHandler);
    }

    private static void OnLineNative(int id, IntPtr linePtr)
    {
        string line;
        try
        {
            line = RustIoInterop.PtrToString(linePtr);
        }
        finally
        {
            // line 由 Rust CString.into_raw 泄漏给托管侧，拷出后立即释放
            RustIoInterop.FreeString(linePtr);
        }

        try
        {
            LineReceived?.Invoke(id, line);
        }
        catch
        {
            // 订阅方异常不得穿透原生回调栈
        }
    }

    private static void OnExitNative(int id, int code)
    {
        try
        {
            Exited?.Invoke(id, code);
        }
        catch
        {
        }
    }
}
