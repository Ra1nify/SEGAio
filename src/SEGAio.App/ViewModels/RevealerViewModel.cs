using System.Buffers.Binary;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using SEGAio.Services;

namespace SEGAio.ViewModels;

/// <summary>
/// </summary>
public sealed partial class RevealerViewModel : ObservableObject
{
    private readonly DispatcherQueue _dispatcher;

    public RevealerViewModel(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
    }

    [ObservableProperty]
    public partial string Status { get; set; } = "已停止";

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    public byte[] Air { get; } = new byte[6];

    public byte[] Slider { get; } = new byte[32];

    public bool Test { get; private set; }
    public bool Service { get; private set; }

    public int Mu3Stick { get; private set; }

    public bool[] Mu3Buttons { get; } = new bool[9];

    public byte[] Mai2Bits { get; } = new byte[5];

    public List<string> HexLines { get; } = new();

    public string CurrentVariety { get; private set; } = "chusan";
    public string CurrentMinor { get; private set; } = "Rustnithm";
    public int CurrentPollMs { get; private set; } = 16;
    public int CurrentDebugLevel { get; private set; }

    public event Action? DataUpdated;

    private bool _callbackRegistered;

    public void Start(string variety, string minor) => Start(variety, minor, CurrentPollMs, CurrentDebugLevel);

    public void Start(string variety, string minor, int pollMs, int debugLevel)
    {
        EnsureCallback();
        CurrentVariety = variety;
        CurrentMinor = minor;
        CurrentPollMs = pollMs > 0 ? pollMs : 16;
        CurrentDebugLevel = debugLevel;
        var family = FamilyOf(variety);
        var config = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["majorType"] = family,
            ["minorType"] = minor,
            ["sharedMem"] = ShmemFor(family, minor),
            ["pollMs"] = CurrentPollMs,
            ["debugLevel"] = CurrentDebugLevel,
        });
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

    public static string FamilyOf(string variety) => (variety ?? "").ToLowerInvariant() switch
    {
        "mu3" => "Mu3",
        "mai2" => "Mai2",
        _ => "Chusan",
    };

    private static readonly Dictionary<string, Dictionary<string, string>> ShmemTable = new()
    {
        ["Chusan"] = new()
        {
            ["Rustnithm"] = "RustnithmSharedMemory",
            ["LaveritaV2"] = "fcfe5b1100568d65af167d81acbed71d",
            ["LaveritaV3"] = "fcfe5b1100568d65af167d81acbed71d",
            ["TasollerV1"] = "fcfe5b1100568d65af167d81acbed71d",
            ["TasollerV2"] = "fcfe5b1100568d65af167d81acbed71d",
            ["TasollerPlus"] = "fcfe5b1100568d65af167d81acbed71d",
            ["Yubideck"] = @"Global\yubideck_shmem_id",
        },
        ["Mu3"] = new()
        {
            ["Yuangeki"] = @"Global\mu3_generic_id",
            ["Ontroller"] = @"Global\mu3_generic_id",
            ["Default"] = @"Global\mu3_generic_id",
        },
        ["Mai2"] = new()
        {
            ["ADX"] = @"Global\mai2_generic_id",
            ["NDX"] = @"Global\mai2_generic_id",
            ["Maitroller"] = @"Global\mai2_generic_id",
            ["Default"] = @"Global\mai2_generic_id",
        },
    };

    private static string ShmemFor(string family, string minor) =>
        ShmemTable.TryGetValue(family, out var byMinor) &&
        byMinor.TryGetValue(minor, out var name) ? name : "";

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

        _dispatcher.TryEnqueue(() => ApplyPatch(json));
    }

    private void ApplyPatch(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var anyData = false;

            if (root.TryGetProperty("hex_line", out var hex))
            {
                Status = hex.GetString() ?? Status;
                if (hex.GetString() is { } line)
                {
                    HexLines.Add(line);
                    if (HexLines.Count > 256) HexLines.RemoveAt(0);
                    anyData = true;
                }
            }

            if (root.TryGetProperty("chusan_raw", out var rawEl) &&
                DecodeBase64(rawEl) is { } raw && raw.Length >= 34)
            {
                Test = (raw[0] & 1) != 0;
                Service = (raw[0] & 2) != 0;
                for (var i = 0; i < 6; i++)
                {
                    Air[i] = (byte)((raw[1] >> i) & 1);
                }
                Array.Copy(raw, 2, Slider, 0, 32);
                Status = "读取中";
                anyData = true;
            }

            if (root.TryGetProperty("mu3_raw", out var mu3El) &&
                DecodeBase64(mu3El) is { } mu3 && mu3.Length >= 4)
            {
                Mu3Stick = BinaryPrimitives.ReadInt16LittleEndian(mu3);
                var mask = BinaryPrimitives.ReadUInt16LittleEndian(mu3.AsSpan(2));
                for (var i = 0; i < 9; i++)
                {
                    Mu3Buttons[i] = ((mask >> i) & 1) == 1;
                }
                Status = "读取中";
                anyData = true;
            }

            if (root.TryGetProperty("mai2_raw", out var mai2El) &&
                DecodeBase64(mai2El) is { } mai2 && mai2.Length >= 5)
            {
                Array.Copy(mai2, Mai2Bits, 5);
                Status = "读取中";
                anyData = true;
            }

            if (anyData) DataUpdated?.Invoke();
        }
        catch (JsonException)
        {
        }
    }

    private static byte[]? DecodeBase64(JsonElement el)
    {
        try
        {
            var s = el.GetString();
            return string.IsNullOrEmpty(s) ? null : Convert.FromBase64String(s);
        }
        catch
        {
            return null;
        }
    }
}
