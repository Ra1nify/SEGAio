using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using SEGAio.Services;

namespace SEGAio.ViewModels;

/// <summary>
/// Revealer 桥接 ViewModel（Spike 版）：P/Invoke rust_io.dll，
/// 回调在 Rust 线程到达，经 DispatcherQueue 切回 UI 线程更新状态与数据。
/// 全量阶段改为 DI 注入；此处以 Shared 单例让壳子状态栏与页面共用同一份状态。
/// </summary>
public sealed partial class RevealerViewModel : ObservableObject
{
    public static RevealerViewModel Shared { get; } = new();

    [ObservableProperty]
    public partial string Status { get; set; } = "已停止";

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    /// AIR 6 路（0/1），与 Flutter 版 34 字节协议解析结果一致。
    public byte[] Air { get; } = new byte[6];

    /// Slider 32 路压力值 0-255。
    public byte[] Slider { get; } = new byte[32];

    public bool Test { get; private set; }
    public bool Service { get; private set; }

    /// 数据到达事件（UI 线程上触发，页面据此重绘画布）。
    public event Action? DataUpdated;

    private DispatcherQueue? _dispatcher;
    private bool _callbackRegistered;

    public void AttachDispatcher(DispatcherQueue dispatcher) => _dispatcher = dispatcher;

    public void Start(string variety, string minor)
    {
        EnsureCallback();
        var config = $$"""
            {"majorType":"Chusan","minorType":"{{minor}}","sharedMem":"RustnithmSharedMemory","pollMs":16,"debugLevel":1}
            """;
        _ = variety;
        var rc = RustIoInterop.Start(config);
        IsRunning = rc == 0;
        Status = rc == 0 ? "读取中（等待共享内存…）" : $"启动失败（码 {rc}）";
    }

    public void Stop()
    {
        if (IsRunning) RustIoInterop.Stop();
        IsRunning = false;
        Status = "已停止";
    }

    private void EnsureCallback()
    {
        if (_callbackRegistered) return;
        _callbackRegistered = true;
        RustIoInterop.CallbackHandler = OnNativeCallback;
        RustIoInterop.RegisterCallback(RustIoInterop.CallbackHandler);
    }

    private void OnNativeCallback(IntPtr jsonPtr)
    {
        string json;
        try
        {
            json = RustIoInterop.PtrToString(jsonPtr);
        }
        finally
        {
            RustIoInterop.FreeString(jsonPtr);
        }

        var dispatcher = _dispatcher;
        if (dispatcher == null) return;
        dispatcher.TryEnqueue(() => ApplyPatch(json));
    }

    private void ApplyPatch(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("hex_line", out var hex))
            {
                Status = hex.GetString() ?? Status;
            }
            if (root.TryGetProperty("chusan_raw", out var rawEl))
            {
                var raw = Convert.FromBase64String(rawEl.GetString() ?? "");
                if (raw.Length >= 34)
                {
                    Test = (raw[0] & 1) != 0;
                    Service = (raw[0] & 2) != 0;
                    for (var i = 0; i < 6; i++)
                    {
                        Air[i] = (byte)((raw[1] >> i) & 1);
                    }
                    Array.Copy(raw, 2, Slider, 0, 32);
                    Status = "读取中";
                    DataUpdated?.Invoke();
                }
            }
        }
        catch (JsonException)
        {
            // 忽略坏帧（与 Dart 侧行为一致）
        }
    }
}
