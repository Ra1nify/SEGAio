using System.Text.Json;
using System.Text.Json.Serialization;
using SEGAio.Models;

namespace SEGAio.Core.Services;

/// <summary>
/// 进程内单例项目仓库（移植自 Flutter 版 lib/shared/project_store.dart +
/// database.dart）：页面通过 <see cref="Projects"/> 读取、通过 Add/RemoveById/
/// Save 修改，变更经 projects.json 落盘并触发 <see cref="Changed"/>。
/// </summary>
public sealed class ProjectStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // 兼容旧版 Dart 写入的小写字段名（id/name/path）与新版的 PascalCase 字段名。
        PropertyNameCaseInsensitive = true,
        Converters = { new TolerantNullableBoolConverter() },
    };

    private readonly object _gate = new();
    private List<Project> _projects = [];
    private bool _loaded;

    public static ProjectStore Instance { get; } = new();

    public event EventHandler? Changed;

    /// <summary>不可变副本（与 Dart 版 List.unmodifiable 对应）；元素对象为同一引用，就地修改后调用 SaveAsync 落盘。</summary>
    public IReadOnlyList<Project> Projects
    {
        get
        {
            lock (_gate)
            {
                return new List<Project>(_projects).AsReadOnly();
            }
        }
    }

    public bool IsLoaded
    {
        get
        {
            lock (_gate)
            {
                return _loaded;
            }
        }
    }

    public async Task LoadAsync(string dataDir, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_loaded) return;
        }

        List<Project> loaded = [];
        var file = Path.Combine(dataDir, "projects.json");
        try
        {
            if (File.Exists(file))
            {
                var text = await File.ReadAllTextAsync(file, ct);
                // 顶层必须是 JSON 数组：非数组顶层（含 null 以外的标量/对象）在此抛错并被下行 catch 收为 []
                if (JsonSerializer.Deserialize<List<Project>>(text, JsonOptions) is { } parsed)
                {
                    loaded = parsed;
                }
            }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // 与 Dart JsonDbService 一致：损坏 JSON 返回空列表、不抛
            loaded = [];
        }

        loaded.Sort((a, b) => a.SortIndex.CompareTo(b.SortIndex));
        lock (_gate)
        {
            _projects = loaded;
            _loaded = true;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task AddAsync(string dataDir, Project p, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _projects = [.. _projects, p];
        }

        await PersistAsync(dataDir, ct);
    }

    public async Task RemoveByIdAsync(string dataDir, string id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _projects = _projects.Where(e => !string.Equals(e.Id, id, StringComparison.Ordinal)).ToList();
        }

        await PersistAsync(dataDir, ct);
    }

    /// <summary>项目对象已就地修改后调用，重新落盘并通知监听者。</summary>
    public Task SaveAsync(string dataDir, CancellationToken ct = default) => PersistAsync(dataDir, ct);

    private async Task PersistAsync(string dataDir, CancellationToken ct)
    {
        List<Project> snapshot;
        lock (_gate)
        {
            snapshot = new List<Project>(_projects);
        }

        // 与 Dart 版一致：存副本并按 SortIndex 排序（不改变内存列表顺序）
        var sorted = snapshot.OrderBy(p => p.SortIndex).ToList();
        var json = JsonSerializer.Serialize(sorted, JsonOptions);
        Directory.CreateDirectory(dataDir);
        await File.WriteAllTextAsync(Path.Combine(dataDir, "projects.json"), json, ct);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// silent_launch/auto_revealer 覆写：Dart 版以 -1/0/1 整数编码、bool? 属性以
    /// true/false/null 编码，两者读取都接受（写入走 bool? 标准编码）。
    /// </summary>
    private sealed class TolerantNullableBoolConverter : JsonConverter<bool?>
    {
        public override bool? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.True:
                    return true;
                case JsonTokenType.False:
                    return false;
                case JsonTokenType.Null:
                    return null;
                case JsonTokenType.Number when reader.TryGetInt32(out var v):
                    return v switch
                    {
                        1 => true,
                        0 => false,
                        -1 => null,
                        _ => throw new JsonException($"Invalid nullable bool override value: {v}"),
                    };
                default:
                    throw new JsonException($"Unexpected token {reader.TokenType} for nullable bool override.");
            }
        }

        public override void Write(Utf8JsonWriter writer, bool? value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteBooleanValue(value.Value);
            }
        }
    }
}
