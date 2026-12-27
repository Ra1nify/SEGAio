using System.Runtime.InteropServices;

namespace SEGAio.Services;

/// <summary>
/// </summary>
internal static partial class LauncherInterop
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void LineCallback(int id, IntPtr linePtr);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ExitCallback(int id, int code);

    internal static LineCallback? LineHandler { get; set; }
    internal static ExitCallback? ExitHandler { get; set; }

    public static event Action<int, string>? LineReceived;

    public static event Action<int, int>? Exited;

    private static int _nextId;
    private static bool _registered;

    [LibraryImport("rust_io.dll", EntryPoint = "launcher_register_callbacks")]
    internal static partial void RegisterCallbacks(
        [MarshalAs(UnmanagedType.FunctionPtr)] LineCallback onLine,
        [MarshalAs(UnmanagedType.FunctionPtr)] ExitCallback onExit);

    [LibraryImport("rust_io.dll", EntryPoint = "launcher_start", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int StartNative(int id, string batPath, string workDir);

    [LibraryImport("rust_io.dll", EntryPoint = "launcher_stop")]
    internal static partial int StopNative(int id);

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

    public static void Stop(int id)
    {
        if (id <= 0) return;
        try
        {
            StopNative(id);
        }
        catch (DllNotFoundException)
        {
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
            RustIoInterop.FreeString(linePtr);
        }

        try
        {
            LineReceived?.Invoke(id, line);
        }
        catch
        {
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
